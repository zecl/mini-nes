#if !FABLE_COMPILER
namespace MiniNes

open System
open System.IO
open System.Security.Cryptography
open System.Text.Json
open MiniNes.Cartridge
open MiniNes.Mapper
open MiniNes.Apu
open MiniNes.Machine
open MiniNes.SaveStateDto

/// MiniNes のどこでもセーブ。
/// ★純粋: toDto / applyDto（File I/O なし）。不純: serialize / deserialize は byte[] のみ。
/// スロット path の結合は Frontend（お手本 Silk の saveSlot/loadSlot）。
/// 模範解答: src/FsNes.Core/Emulator/SaveState.fs（思想の移植・バイト互換はしない）。
module SaveState =

    let private jsonOptions = JsonSerializerOptions(WriteIndented = false)

    // ===== ROM 識別 =====

    /// 静的 ROM 識別用ハッシュ（16 進小文字）。
    /// ★CHR-RAM 本体はセーブで変わるのでハッシュ材料に入れない。
    /// 材料: Prg ∥ Mapper(1B) ∥ ChrIsRam(1B) ∥（CHR-ROM 時のみ Chr）
    let romHash (cart: Cartridge) : string =
        use sha = SHA256.Create()
        use ms = new MemoryStream()
        ms.Write(cart.Prg, 0, cart.Prg.Length)
        ms.WriteByte(byte (cart.Mapper &&& 0xFF))
        ms.WriteByte(if cart.ChrIsRam then 1uy else 0uy)

        if not cart.ChrIsRam then
            ms.Write(cart.Chr, 0, cart.Chr.Length)

        ms.Position <- 0L
        sha.ComputeHash ms
        |> Array.map (fun b -> b.ToString("x2"))
        |> String.concat ""

    // ===== Mirror / Mapper =====

    let mirrorToInt (m: NametableMirror) : int =
        match m with
        | Horizontal -> 0
        | Vertical -> 1

    let intToMirror (i: int) : NametableMirror =
        if i = 1 then Vertical else Horizontal

    let private mapperToDto (m: MapperState) : MapperDto =
        match m with
        | Nrom ->
            { Kind = KindNrom
              UxromPrgBank = 0 }
        | Uxrom s ->
            { Kind = KindUxrom
              UxromPrgBank = s.PrgBank }

    let private mapperFromDto (d: MapperDto) : Result<MapperState, string> =
        match d.Kind with
        | k when k = KindNrom -> Ok Nrom
        | k when k = KindUxrom -> Ok(Uxrom { PrgBank = d.UxromPrgBank })
        | k -> Error(sprintf "未対応の Mapper Kind: %d" k)

    // ===== toDto / applyDto =====

    /// machine の動的状態を DTO へ（FrameBuffer・PCM 除外）。
    let toDto (machine: Machine) : Result<SaveState, string> =
        match machine.Bus.Cart, machine.Bus.Ppu with
        | None, _ -> Error "ROM がロードされていません（Cart が無い）"
        | _, None -> Error "PPU が初期化されていません"
        | Some cart, Some ppu ->
            let apu = machine.Bus.Apu

            Ok
                { FormatVersion = FormatVersion
                  RomHash = romHash cart
                  RomName = ""
                  Cpu = machine.Cpu
                  Ram = Array.copy machine.Bus.Ram
                  PrgRam = Array.copy machine.Bus.PrgRam
                  Ppu =
                    { Ctrl = ppu.Ctrl
                      Mask = ppu.Mask
                      Status = ppu.Status
                      OamAddr = ppu.OamAddr
                      Oam = Array.copy ppu.Oam
                      V = ppu.V
                      T = ppu.T
                      X = ppu.X
                      W = ppu.W
                      ReadBuf = ppu.ReadBuf
                      Scanline = ppu.Scanline
                      Cycle = ppu.Cycle
                      FrameCount = ppu.FrameCount
                      NmiPending = ppu.NmiPending
                      Vram = Array.copy ppu.Vram
                      Palette = Array.copy ppu.Palette
                      BgLine = Array.copy ppu.BgLine }
                  ChrRam = if cart.ChrIsRam then Array.copy cart.Chr else [||]
                  Mapper = mapperToDto machine.Bus.Mapper
                  Controller = machine.Bus.Controller
                  Apu =
                    { FrameCounter = apu.FrameCounter
                      Pulse1 = apu.Pulse1
                      Pulse2 = apu.Pulse2
                      Triangle = apu.Triangle
                      Noise = apu.Noise
                      Dmc = apu.Dmc
                      EvenCycle = apu.EvenCycle
                      FrameIrq = apu.FrameIrq
                      SampleAcc = apu.SampleAcc }
                  MirrorInt = mirrorToInt cart.Mirror }

    /// DTO を「正しい ROM を load 済み」の machine へ上書き注入する。
    /// 失敗時は現状の machine を壊さない（呼び出し側が旧値を保持）。
    let applyDto (machine: Machine) (s: SaveState) : Result<Machine, string> =
        if s.FormatVersion <> FormatVersion then
            Error(sprintf "セーブフォーマット版が不一致: %d（期待 %d）" s.FormatVersion FormatVersion)
        else
            match machine.Bus.Cart, machine.Bus.Ppu with
            | None, _ -> Error "ROM がロードされていません（Cart が無い）"
            | _, None -> Error "PPU が初期化されていません"
            | Some cart, Some ppu ->
                if romHash cart <> s.RomHash then
                    Error "セーブの ROM が現在ロード中の ROM と一致しません（別 ROM のセーブは適用できません）"
                else
                    match mapperFromDto s.Mapper with
                    | Error e -> Error e
                    | Ok mapper ->
                        // in-place 配列（共有参照を壊さないよう既存バッファへ blit）
                        Array.blit s.Ram 0 machine.Bus.Ram 0 (min s.Ram.Length machine.Bus.Ram.Length)
                        Array.blit s.PrgRam 0 machine.Bus.PrgRam 0 (min s.PrgRam.Length machine.Bus.PrgRam.Length)

                        if cart.ChrIsRam && s.ChrRam.Length > 0 then
                            Array.blit s.ChrRam 0 cart.Chr 0 (min s.ChrRam.Length cart.Chr.Length)

                        Array.blit s.Ppu.Oam 0 ppu.Oam 0 (min s.Ppu.Oam.Length ppu.Oam.Length)
                        Array.blit s.Ppu.Vram 0 ppu.Vram 0 (min s.Ppu.Vram.Length ppu.Vram.Length)
                        Array.blit s.Ppu.Palette 0 ppu.Palette 0 (min s.Ppu.Palette.Length ppu.Palette.Length)
                        Array.blit s.Ppu.BgLine 0 ppu.BgLine 0 (min s.Ppu.BgLine.Length ppu.BgLine.Length)

                        let ppu' =
                            { ppu with
                                Ctrl = s.Ppu.Ctrl
                                Mask = s.Ppu.Mask
                                Status = s.Ppu.Status
                                OamAddr = s.Ppu.OamAddr
                                V = s.Ppu.V
                                T = s.Ppu.T
                                X = s.Ppu.X
                                W = s.Ppu.W
                                ReadBuf = s.Ppu.ReadBuf
                                Scanline = s.Ppu.Scanline
                                Cycle = s.Ppu.Cycle
                                FrameCount = s.Ppu.FrameCount
                                NmiPending = s.Ppu.NmiPending
                                // Oam/Vram/Palette/BgLine/FrameBuffer は既存配列参照を維持
                                FrameBuffer = ppu.FrameBuffer }

                        let apu' =
                            { FrameCounter = s.Apu.FrameCounter
                              Pulse1 = s.Apu.Pulse1
                              Pulse2 = s.Apu.Pulse2
                              Triangle = s.Apu.Triangle
                              Noise = s.Apu.Noise
                              Dmc = s.Apu.Dmc
                              EvenCycle = s.Apu.EvenCycle
                              FrameIrq = s.Apu.FrameIrq
                              SampleAcc = s.Apu.SampleAcc
                              // PCM は捨てて再充填（Silk load 後の ClearAndPause と同思想）
                              PcmBuffer = machine.Bus.Apu.PcmBuffer
                              PcmWrite = 0
                              PcmCount = 0 }

                        let cart' = { cart with Mirror = intToMirror s.MirrorInt }

                        let bus' =
                            { machine.Bus with
                                Cart = Some cart'
                                Mapper = mapper
                                Controller = s.Controller
                                Ppu = Some ppu'
                                Apu = apu' }

                        Ok { Cpu = s.Cpu; Bus = bus' }

    // ===== 直列化 =====

    let serialize (s: SaveState) : byte[] =
        JsonSerializer.SerializeToUtf8Bytes(s, jsonOptions)

    let deserialize (bytes: byte[]) : Result<SaveState, string> =
        try
            match JsonSerializer.Deserialize<SaveState>(bytes, jsonOptions) with
            | null -> Error "セーブデータのデシリアライズに失敗しました（null）"
            | s -> Ok s
        with ex ->
            Error(sprintf "セーブデータのデシリアライズに失敗: %s" ex.Message)

    /// スロットのファイル名（葉）。root dir は Frontend が決める。
    let slotFileName (romName: string) (slot: int) : string =
        let baseName = Path.GetFileNameWithoutExtension romName
        sprintf "%s.slot%d.savestate.json" baseName slot
#else
namespace MiniNes
// Fable ビルドでは STJ/SHA256 セーブを載せない（ブラウザ savestate は第8部範囲外）
module SaveState =
    let notAvailableOnFable = true
#endif
