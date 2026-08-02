namespace MiniNes.Cpu

open MiniNes

// 1 命令を実行するディスパッチャ。第1部の巨大 match は、ここで
// 「fetch → 表引き → resolve → execute」の 4 段に分解される。
// お手本の FsNes.Core の Cpu.stepContext を、第2部スコープ（割込サービス・ダミーリード無し）に縮約。
module Cpu =
    let private executeInstruction (ctx: CpuStepContext) (opcode: byte) : Result<CpuStepContext, CpuError> =
        match OpcodeTable.table.[int opcode] with
        | None -> Error(InvalidOpcode opcode)
        | Some entry ->
            let cpu = ctx.Cpu
            // Fable JS: PC 加算を 16bit に閉じる（.NET では冗長＝no-op）
            let operandPc = (cpu.PC + 1us) &&& 0xFFFFus
            let nextPc = (operandPc + uint16 (Instruction.operandSize entry.Mode)) &&& 0xFFFFus

            match Addressing.resolve ctx operandPc entry.Mode with
            | Error e -> Error e
            | Ok(ctx', resolution) ->
                let pageCycles =
                    if entry.HasPagePenalty then uint64 resolution.ExtraCycles else 0UL

                // PC を次命令へ進め、基本サイクル＋ページ跨ぎ余剰を加算してから Execute。
                let ctx1 =
                    { ctx' with
                        Cpu =
                            { cpu with
                                PC = nextPc
                                Cycles = cpu.Cycles + uint64 entry.BaseCycles + pageCycles } }

                entry.Execute ctx1 resolution

    /// 1 命令を実行し、更新後の CpuStepContext を返す。
    let step (ctx: CpuStepContext) : Result<CpuStepContext, CpuError> =
        let opcode, bus' = Bus.read ctx.Bus ctx.Cpu.PC
        executeInstruction { ctx with Bus = bus' } opcode
