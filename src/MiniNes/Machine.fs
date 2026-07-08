// CPU・PPU・Cartridge を 1 つに結線して 1 本の ROM を動かす。第1部のゴール。
module MiniNes.Machine

open System.IO
open System.IO.Compression
open MiniNes.Cartridge
open MiniNes.Cpu
open MiniNes.Ppu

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

    let bus =
        { Bus.initial () with
            Cart = Some cart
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
            if target = pc then stop <- true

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

/// 1 命令実行し、消費サイクル ×3 だけ PPU を進める。NMI エッジが立てば次に service する。
/// 戻り値: (新Cpu, 新Bus, このstepでNMIエッジが立ったか)
let private stepOnce (cpu: CpuState) (bus: Bus.BusState) : CpuState * Bus.BusState * bool =
    let before = cpu.Cycles
    match Cpu.step { Cpu = cpu; Bus = bus } with
    | Ok ctx ->
        let dots = int (ctx.Cpu.Cycles - before) * 3
        let bus', nmi = tickPpu ctx.Bus dots
        ctx.Cpu, bus', nmi
    | Error e -> failwithf "CPU エラー: %A (PC=$%04X)" e cpu.PC

/// 1 フレーム分（FrameCount が 1 増えるまで）CPU/PPU を駆動する。NMI エッジで serviceNmi を挟む。
let runFrame (m: Machine) : Machine =
    let startFrame =
        match m.Bus.Ppu with Some p -> p.FrameCount | None -> 0UL
    let mutable cpu = m.Cpu
    let mutable bus = m.Bus
    let mutable guard = 0
    let frameOf (b: Bus.BusState) = match b.Ppu with Some p -> p.FrameCount | None -> 0UL
    while frameOf bus = startFrame && guard < 100000 do
        let cpu', bus', nmi = stepOnce cpu bus
        cpu <- cpu'
        bus <- bus'
        if nmi then
            let ctx = Interrupt.serviceNmi { Cpu = cpu; Bus = bus }
            cpu <- ctx.Cpu
            bus <- ctx.Bus
        guard <- guard + 1
    { Cpu = cpu; Bus = bus }

/// 現在の画面を 256x240 の RGBA で返す。
let renderToRgba (m: Machine) : byte[] =
    match m.Bus.Ppu, m.Bus.Cart with
    | Some ppu, Some cart ->
        PpuBackground.renderFrame ppu cart // Task 1 は一発描画（ch3-4 で撤去）
        let out = Array.zeroCreate<byte> (256 * 240 * 4)
        for i in 0 .. 256 * 240 - 1 do
            let argb = ppu.FrameBuffer.[i]
            out.[i * 4] <- byte (argb >>> 16) // R
            out.[i * 4 + 1] <- byte (argb >>> 8) // G
            out.[i * 4 + 2] <- byte argb // B
            out.[i * 4 + 3] <- 0xFFuy // A
        out
    | _ -> Array.zeroCreate (256 * 240 * 4)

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

let private crcTable =
    Array.init 256 (fun n ->
        let mutable c = uint32 n

        for _ in 0..7 do
            c <- if c &&& 1u <> 0u then 0xEDB88320u ^^^ (c >>> 1) else c >>> 1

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
    let ihdr = Array.concat [ be32 (uint32 w); be32 (uint32 h); [| 8uy; 6uy; 0uy; 0uy; 0uy |] ]
    let signature = [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 0x0Duy; 0x0Auy; 0x1Auy; 0x0Auy |]
    let png = Array.concat [ signature; chunk "IHDR" ihdr; chunk "IDAT" zlib; chunk "IEND" [||] ]
    File.WriteAllBytes(path, png)
