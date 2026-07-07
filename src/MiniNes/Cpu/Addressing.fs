namespace MiniNes.Cpu

open MiniNes

// アドレッシングモードに従って「実効アドレス」を解決する。
// ★MiniNes の Bus.read は (値, 新Bus) を返す（お手本の FsNes.Core は (bus, 値) で逆順）。
//   以下その順で受ける。$2002 読みの副作用ゆえ新 Bus も返るので受け直す。
// Task 1（ch2-1）ではまず Hello,World! が使うモードだけ実装する。残りは Task 2（ch2-2）。
module Addressing =
    let private readWord (ctx: CpuStepContext) (addr: uint16) =
        let lo, bus' = Bus.read ctx.Bus addr
        let hi, bus'' = Bus.read bus' (addr + 1us)
        ({ ctx with Bus = bus'' }, uint16 lo ||| (uint16 hi <<< 8))

    let private pageCrossed (a: uint16) (b: uint16) =
        if (a &&& 0xFF00us) <> (b &&& 0xFF00us) then 1 else 0

    let private ok ctx addr extra : Result<CpuStepContext * AddressResolution, CpuError> =
        Ok(ctx, { Address = addr; ExtraCycles = extra })

    /// 実効アドレスを解決する。
    let resolve
        (ctx: CpuStepContext)
        (operandPc: uint16)
        (mode: AddressingMode)
        : Result<CpuStepContext * AddressResolution, CpuError> =
        match mode with
        | Implied
        | Accumulator -> ok ctx 0us 0
        | Immediate -> ok ctx operandPc 0
        | Absolute ->
            let ctx', addr = readWord ctx operandPc
            ok ctx' addr 0
        | AbsoluteX ->
            let ctx', base' = readWord ctx operandPc
            // 6502 の uint16 加算は 0xFFFF で折り返す（&&& 0xFFFFus で明示）。
            let addr = (base' + uint16 ctx'.Cpu.X) &&& 0xFFFFus
            ok ctx' addr (pageCrossed base' addr)
        | Relative ->
            let offset, bus' = Bus.read ctx.Bus operandPc
            ok { ctx with Bus = bus' } (uint16 (int operandPc + 1 + int (int8 offset))) 0
        // Task 2（ch2-2）で全モードを実装する。それまで未使用モードは仮に 0。
        | _ -> ok ctx 0us 0
