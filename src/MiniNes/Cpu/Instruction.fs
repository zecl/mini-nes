namespace MiniNes.Cpu

// opcode テーブルの 1 エントリ。opcode 1 バイトごとに「命令の実行関数・アドレッシングモード・
// 基本サイクル数」を束ねる。★Execute が関数値（第一級）としてここに乗るのが F# の見せ場。
//   お手本の FsNes.Core の InstructionEntry から、第2部では DummyRead（実機ダミーリード方針）を
//   落とした縮約版（バス副作用の話ゆえ第3部以降で扱う）。
[<NoComparison; NoEquality>]
type InstructionEntry =
    { Mnemonic: string
      Mode: AddressingMode
      BaseCycles: int
      // read 命令はページ跨ぎで +1 サイクル。store/RMW 命令は BaseCycles に含む＝false。
      HasPagePenalty: bool
      Execute: CpuStepContext -> AddressResolution -> Result<CpuStepContext, CpuError> }

module Instruction =
    // 命令のオペランド長（バイト数）。PC を次の命令へ進めるのに使う。
    let operandSize (mode: AddressingMode) =
        match mode with
        | Implied
        | Accumulator -> 0
        | Immediate
        | ZeroPage
        | ZeroPageX
        | ZeroPageY
        | IndirectX
        | IndirectY
        | Relative -> 1
        | Absolute
        | AbsoluteX
        | AbsoluteY
        | Indirect -> 2
