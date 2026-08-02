// CPU・PPU・Cartridge を 1 つに結線して 1 本の ROM を動かす。第1部のゴール。
module MiniNes.Machine

#if !FABLE_COMPILER
open System.IO
open System.IO.Compression
#endif
open MiniNes.Cartridge
open MiniNes.Mapper
open MiniNes.Cpu
open MiniNes.Ppu
open MiniNes.Input
open MiniNes.Apu

// ★不変設計: Machine は「CPU レジスタ(CpuState)」と「メモリ側(BusState)」の組。
//   どちらも不変レコード。実行するたびに新しい Machine を作って返す。
// BusState が [<NoComparison; NoEquality>] のため、それを含む Machine も同様に明示する。
[<NoComparison; NoEquality>]
type Machine = { Cpu: CpuState; Bus: Bus.BusState }

/// ROM バイト列を読み込み、CPU/PPU/Cartridge を結線して、リセットベクタ（$FFFC/$FFFD）から
/// PC を設定した Machine を返す。
let loadRom (rom: byte[]) : Machine =
    let cart = parseINes rom
    let ppu = Ppu.create ()

    let mapper =
        match Mapper.create cart with
        | Some m -> m
        | None -> failwithf "未対応の Mapper: %d" cart.Mapper

    let bus =
        { Bus.initial () with
            Cart = Some cart
            Mapper = mapper
            Ppu = Some ppu }

    // リセットベクタ $FFFC(下位)/$FFFD(上位) から開始 PC を読む（read は (値,新Bus) ゆえ受け直す）。
    let lo, bus = Bus.read bus 0xFFFCus
    let hi, bus = Bus.read bus 0xFFFDus

    let cpu =
        { CpuState.initial with
            PC = uint16 lo ||| (uint16 hi <<< 8) }

    { Cpu = cpu; Bus = bus }

/// 最大 maxSteps 命令まで step し、forever ループ（JMP が自分自身へ）に到達したら止める。
/// ★不変ゆえ、実行後の【新しい Machine】を返す（cpu/bus を順に受け直す）。
let runUntilForever (m: Machine) (maxSteps: int) : Machine =
    let mutable cpu = m.Cpu
    let mutable bus = m.Bus
    let mutable i = 0
    let mutable stop = false

    while not stop && i < maxSteps do
        let pc = cpu.PC
        // JMP abs($4C) かつジャンプ先 == 現在の PC なら forever ループ。read は (値,新Bus)。
        let op, bus1 = Bus.read bus pc
        bus <- bus1

        if op = 0x4Cuy then
            let lo, bus2 = Bus.read bus (pc + 1us)
            let hi, bus3 = Bus.read bus2 (pc + 2us)
            bus <- bus3
            let target = uint16 lo ||| (uint16 hi <<< 8)

            if target = pc then
                stop <- true

        if not stop then
            // ★step は新 API＝CpuStepContext を受け Result を返す。CpuStepContext と Machine は
            //   同名フィールド {Cpu;Bus} ゆえ型注釈で CpuStepContext と明示する。
            match Cpu.step ({ Cpu = cpu; Bus = bus }: CpuStepContext) with
            | Ok ctx' ->
                cpu <- ctx'.Cpu
                bus <- ctx'.Bus
                i <- i + 1
            | Error e -> failwithf "CPU エラー: %A (PC=$%04X)" e cpu.PC

    { Cpu = cpu; Bus = bus }

/// PPU を n ドット進め、NMI エッジがあれば bus に反映しつつ true を返す。
let private tickPpu (bus: Bus.BusState) (dots: int) : Bus.BusState * bool =
    match bus.Ppu, bus.Cart with
    | Some ppu, Some cart ->
        let ppu', nmi = Ppu.Ppu.tick ppu cart dots
        { bus with Ppu = Some ppu' }, nmi
    | _ -> bus, false

/// 1 命令実行し、消費サイクル ×3 だけ PPU を進める。
/// 戻り値の bool = vblank 突入 NMI エッジのみ（advanceClock 由来）。
/// ★arm NMI（$2000 書込由来の NmiPending）はここでは消費しない＝下の advanceInstruction が
///   1 命令遅延で配送する。
let private stepOnce (cpu: CpuState) (bus: Bus.BusState) : CpuState * Bus.BusState * bool =
    let before = cpu.Cycles

    match Cpu.step { Cpu = cpu; Bus = bus } with
    | Ok ctx ->
        let cycles = int (ctx.Cpu.Cycles - before)
        let bus', nmi = tickPpu ctx.Bus (cycles * 3)
        // APU を消費 CPU サイクル分進める（PPU と同じ「命令の縫い目」・第6部）。
        let bus'' =
            { bus' with
                Apu = Apu.tickCycles bus'.Apu cycles }
        // DMC がサンプルバイトを要求していれば Bus から読んで供給する。
        // ★実機の 4 サイクル CPU 停止（DMA スチール）は省略＝honest gap（音の精度には十分）。
        let bus3 =
            if Apu.dmcNeedsByte bus''.Apu then
                let addr = Apu.dmcAddress bus''.Apu
                let b, busR = Bus.read bus'' addr

                { busR with
                    Apu = Apu.dmcProvideByte busR.Apu b }
            else
                bus''

        ctx.Cpu, bus3, nmi
    | Error e -> failwithf "CPU エラー: %A (PC=$%04X)" e cpu.PC

/// arm NMI（NmiPending）を取り出してクリアする。戻り値 bool = 取り出せたか。
let private takeArmPending (bus: Bus.BusState) : Bus.BusState * bool =
    match bus.Ppu with
    | Some p when p.NmiPending ->
        { bus with
            Ppu = Some { p with NmiPending = false } },
        true
    | _ -> bus, false

/// 1 命令進める共通ルーチン。NMI 配送タイミングは:
///   - vblank 突入 NMI（advanceClock 由来）= 命令直後に即配送。
///   - arm NMI（$2000 で enable 時に VBL 立ち）= 「前命令で立った分」を今命令の後に配送（1 命令遅延）。
///     ★blargg 04-nmi_control #11「immediate occurrence should be after NEXT instruction」に対応。
///     実 6502 では $2000 書込が命令末サイクルで起きるため NMI 認識が 1 命令分遅れる（Core は
///     WantNmi→LastNmi の 1 サイクル遅延で表現）。MiniNes は命令粒度ゆえ 1 命令遅延で近似する。
/// 二重発火防止: vblank と arm が同時でも serviceNmi は 1 回に畳む（nmi の OR）。
let private advanceInstruction (cpu: CpuState) (bus: Bus.BusState) : CpuState * Bus.BusState =
    // 前命令で arm された NMI を先に取り出す（今命令が新たに arm する分と混ざらないよう先にクリア）。
    let bus0, armToService = takeArmPending bus
    let cpu', bus', vblankNmi = stepOnce cpu bus0

    if vblankNmi || armToService then
        let ctx = Interrupt.serviceNmi { Cpu = cpu'; Bus = bus' }
        ctx.Cpu, ctx.Bus
    // APU の IRQ ライン（フレーム IRQ）がアサート中で CPU の I フラグが下りていれば配送する。
    // レベル駆動＝$4015 読みでクリアされるまでアサート継続（NMI が同時なら NMI 優先）。
    elif Apu.irqAsserted bus'.Apu && (cpu'.P &&& StatusFlags.I) = 0uy then
        let ctx = Interrupt.serviceIrq { Cpu = cpu'; Bus = bus' }
        ctx.Cpu, ctx.Bus
    else
        cpu', bus'

/// 1 命令実行し、NMI 配送まで済ませた新しい Machine を返す。
/// blargg ランナー（PC ハング検出・ネームテーブル走査）が命令粒度で回すために使う。
let step (m: Machine) : Machine =
    let cpu, bus = advanceInstruction m.Cpu m.Bus
    { Cpu = cpu; Bus = bus }

/// 1 フレーム分（FrameCount が 1 増えるまで）CPU/PPU を駆動する。NMI 配送は advanceInstruction が扱う。
let runFrame (m: Machine) : Machine =
    let startFrame =
        match m.Bus.Ppu with
        | Some p -> p.FrameCount
        | None -> 0UL

    let mutable cpu = m.Cpu
    let mutable bus = m.Bus
    let mutable guard = 0

    let frameOf (b: Bus.BusState) =
        match b.Ppu with
        | Some p -> p.FrameCount
        | None -> 0UL

    while frameOf bus = startFrame && guard < 100000 do
        let cpu', bus' = advanceInstruction cpu bus
        cpu <- cpu'
        bus <- bus'
        guard <- guard + 1

    { Cpu = cpu; Bus = bus }

/// フロントエンドからのボタン状態反映（bit0=A, 1=B, 2=Select, 3=Start, 4=Up, 5=Down, 6=Left, 7=Right）。
/// 毎フレーム頭に注入する（入力粒度はフレーム単位・遅延最大 1 フレーム）。
let setButtons (m: Machine) (buttons: byte) : Machine =
    { m with
        Bus =
            { m.Bus with
                Controller = Controller.setButtons m.Bus.Controller buttons } }

/// 未読の PCM サンプルを取り出す（フロントエンドの音声供給・WAV 書き出し用）。
let drainAudio (m: Machine) : Machine * int16[] =
    let apu', samples = Apu.drainPcm m.Bus.Apu

    { m with
        Bus = { m.Bus with Apu = apu' } },
    samples

/// PPU の FrameBuffer（ARGB uint32・256×240）。無ければ空配列。
/// ★Fable フロントはこれを直接 canvas に blit する（renderToRgba 経由だと毎フレ確保で FPS 死）。
let frameBuffer (m: Machine) : uint32[] =
    match m.Bus.Ppu with
    | Some ppu -> ppu.FrameBuffer
    | None -> [||]

/// 現在の画面を 256x240 の RGBA で返す（駆動中に蓄積済みの FrameBuffer を変換するだけ）。
/// Silk / PNG / テスト向け。ブラウザのホットパスでは使わない（frameBuffer + 32bit blit）。
let renderToRgba (m: Machine) : byte[] =
    match m.Bus.Ppu with
    | Some ppu ->
        let out = Array.zeroCreate<byte> (256 * 240 * 4)

        for i in 0 .. 256 * 240 - 1 do
            let argb = ppu.FrameBuffer.[i]
            out.[i * 4] <- byte (argb >>> 16)
            out.[i * 4 + 1] <- byte (argb >>> 8)
            out.[i * 4 + 2] <- byte argb
            out.[i * 4 + 3] <- 0xFFuy

        out
    | None -> Array.zeroCreate (256 * 240 * 4)

/// テスト用アクセサ: ネームテーブル（VRAM 2KB）。
let nametable (m: Machine) : byte[] =
    match m.Bus.Ppu with
    | Some ppu -> ppu.Vram
    | None -> [||]

/// テスト用アクセサ: PPUMASK（$2001）。
let ppuMask (m: Machine) : byte =
    match m.Bus.Ppu with
    | Some ppu -> ppu.Mask
    | None -> 0uy

// ── 確認用 PNG 出力（本筋の外・.NET 標準ライブラリのみ・NuGet 依存なし） ──
// ブラウザ（Fable）では System.IO が無いのでネイティブ専用。

#if !FABLE_COMPILER
let private crcTable =
    Array.init 256 (fun n ->
        let mutable c = uint32 n

        for _ in 0..7 do
            c <-
                if c &&& 1u <> 0u then
                    0xEDB88320u ^^^ (c >>> 1)
                else
                    c >>> 1

        c)

let private crc32 (data: byte[]) : uint32 =
    let mutable c = 0xFFFFFFFFu

    for b in data do
        c <- crcTable.[int ((c ^^^ uint32 b) &&& 0xFFu)] ^^^ (c >>> 8)

    c ^^^ 0xFFFFFFFFu

let private adler32 (data: byte[]) : uint32 =
    let mutable a = 1u
    let mutable b = 0u

    for x in data do
        a <- (a + uint32 x) % 65521u
        b <- (b + a) % 65521u

    (b <<< 16) ||| a

let private be32 (v: uint32) : byte[] =
    [| byte (v >>> 24); byte (v >>> 16); byte (v >>> 8); byte v |]

let private chunk (typ: string) (data: byte[]) : byte[] =
    let body = Array.append (System.Text.Encoding.ASCII.GetBytes typ) data
    Array.concat [ be32 (uint32 data.Length); body; be32 (crc32 body) ]

/// 画面を PNG に書き出す（目視確認用）。
let savePng (m: Machine) (path: string) : unit =
    let w, h = 256, 240
    let rgba = renderToRgba m
    let stride = 1 + w * 4
    let raw = Array.zeroCreate<byte> (h * stride)

    for y in 0 .. h - 1 do
        System.Array.Copy(rgba, y * w * 4, raw, y * stride + 1, w * 4)

    let deflated =
        use ms = new MemoryStream()
        let ds = new DeflateStream(ms, CompressionLevel.Optimal, true)
        ds.Write(raw, 0, raw.Length)
        ds.Dispose()
        ms.ToArray()

    let zlib = Array.concat [ [| 0x78uy; 0x9Cuy |]; deflated; be32 (adler32 raw) ]

    let ihdr =
        Array.concat [ be32 (uint32 w); be32 (uint32 h); [| 8uy; 6uy; 0uy; 0uy; 0uy |] ]

    let signature = [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 0x0Duy; 0x0Auy; 0x1Auy; 0x0Auy |]

    let png =
        Array.concat [ signature; chunk "IHDR" ihdr; chunk "IDAT" zlib; chunk "IEND" [||] ]

    File.WriteAllBytes(path, png)
#endif
