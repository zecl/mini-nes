namespace MiniNes

open MiniNes.Cpu
open MiniNes.Input
open MiniNes.Apu

/// セーブステートの直列化専用 DTO。
/// ★方針（模範解答 FsNes.Core.SaveStateDto と同思想・MiniNes 簡約）:
/// - plain record はそのまま埋め込む（Cpu / Controller / APU 各 ch）
/// - DU だけ平坦化（Mapper / NametableMirror → int）
/// - FrameBuffer・APU PCM リングは載せない（出力専用）
/// - FormatVersion は Core（v21 級）と非互換。教材専用空間で 1 から始める
module SaveStateDto =

    [<Literal>]
    let FormatVersion = 1

    [<Literal>]
    let KindNrom = 0

    [<Literal>]
    let KindUxrom = 2

    type MapperDto =
        { Kind: int
          UxromPrgBank: int }

    type PpuDto =
        { Ctrl: byte
          Mask: byte
          Status: byte
          OamAddr: byte
          Oam: byte[]
          V: uint16
          T: uint16
          X: byte
          W: bool
          ReadBuf: byte
          Scanline: int
          Cycle: int
          FrameCount: uint64
          NmiPending: bool
          Vram: byte[]
          Palette: byte[]
          BgLine: byte[] }

    /// PCM リング（PcmBuffer/Write/Count）を除いた APU エミュ状態。
    type ApuDto =
        { FrameCounter: FrameCounter.State
          Pulse1: PulseChannel.State
          Pulse2: PulseChannel.State
          Triangle: TriangleChannel.State
          Noise: NoiseChannel.State
          Dmc: DmcChannel.State
          EvenCycle: bool
          FrameIrq: bool
          SampleAcc: int64 }

    type SaveState =
        { FormatVersion: int
          /// 静的 ROM 識別（別 ROM 誤適用防止）。材料は SaveState.romHash 参照。
          RomHash: string
          RomName: string
          Cpu: CpuState
          Ram: byte[]
          PrgRam: byte[]
          Ppu: PpuDto
          /// CHR-RAM 本体。CHR-ROM 時は空配列。
          ChrRam: byte[]
          Mapper: MapperDto
          Controller: ControllerState
          Apu: ApuDto
          /// 0=Horizontal, 1=Vertical
          MirrorInt: int }
