namespace MiniNes.Cpu

open MiniNes

// ハード割込のサービス（第3部で新設）。第2部で「置き場だけ予約」とした Interrupt.fs を回収する。
// 第3部では NMI（PPU の vblank 由来）のみ。IRQ/BRK の配送は後続。
module Interrupt =
    let private push (ctx: CpuStepContext) (v: byte) : CpuStepContext =
        let bus = Bus.write ctx.Bus (0x0100us ||| uint16 ctx.Cpu.SP) v
        { ctx with Cpu = { ctx.Cpu with SP = (ctx.Cpu.SP - 1uy) &&& 0xFFuy }; Bus = bus }

    /// NMI をサービスする。PC 上位/下位/P（B=0,U=1）を退避し、I をセットして $FFFA ベクタへ跳ぶ。
    /// 実機どおり 7 サイクル消費。
    let serviceNmi (ctx: CpuStepContext) : CpuStepContext =
        let pc = ctx.Cpu.PC
        let ctx = push ctx (byte (pc >>> 8)) // PCH
        let ctx = push ctx (byte pc) // PCL
        // 割込で push する P は B=0・U=1（PHP/BRK と違い B は立てない）。
        let pFlags = (ctx.Cpu.P &&& ~~~StatusFlags.B &&& 0xFFuy) ||| StatusFlags.U
        let ctx = push ctx pFlags
        let lo, bus' = Bus.read ctx.Bus 0xFFFAus
        let hi, bus'' = Bus.read bus' 0xFFFBus
        let vector = uint16 lo ||| (uint16 hi <<< 8)
        { ctx with
            Bus = bus''
            Cpu = { ctx.Cpu with PC = vector; P = StatusFlags.set ctx.Cpu.P StatusFlags.I; Cycles = ctx.Cpu.Cycles + 7UL } }

    /// IRQ をサービスする（第6部で新設＝第2部で後回しにした IRQ 実配送の回収）。
    /// serviceNmi と同型で、ベクタだけ $FFFE/$FFFF。I フラグの確認は呼び出し側（Machine）が行う。
    let serviceIrq (ctx: CpuStepContext) : CpuStepContext =
        let pc = ctx.Cpu.PC
        let ctx = push ctx (byte (pc >>> 8)) // PCH
        let ctx = push ctx (byte pc) // PCL
        let pFlags = (ctx.Cpu.P &&& ~~~StatusFlags.B &&& 0xFFuy) ||| StatusFlags.U
        let ctx = push ctx pFlags
        let lo, bus' = Bus.read ctx.Bus 0xFFFEus
        let hi, bus'' = Bus.read bus' 0xFFFFus
        let vector = uint16 lo ||| (uint16 hi <<< 8)
        { ctx with
            Bus = bus''
            Cpu = { ctx.Cpu with PC = vector; P = StatusFlags.set ctx.Cpu.P StatusFlags.I; Cycles = ctx.Cpu.Cycles + 7UL } }
