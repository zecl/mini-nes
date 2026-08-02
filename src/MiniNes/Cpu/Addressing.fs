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

    // ★NES ハードウェアバグ: 間接 JMP で $xxFF のページ境界をまたぐと、上位バイトは
    //   $xx00 から読む（$(xx+1)00 でなく）。6502 の有名な折返しバグを忠実に再現する。
    let private readWordWithBug (ctx: CpuStepContext) (addr: uint16) =
        let lo, bus' = Bus.read ctx.Bus addr
        // 下位バイトだけ +1 して折り返す（上位ページは固定）。
        let hiAddr = (addr &&& 0xFF00us) ||| uint16 ((byte addr + 1uy) &&& 0xFFuy)
        let hi, bus'' = Bus.read bus' hiAddr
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
        | AbsoluteY ->
            let ctx', base' = readWord ctx operandPc
            let addr = (base' + uint16 ctx'.Cpu.Y) &&& 0xFFFFus
            ok ctx' addr (pageCrossed base' addr)
        | ZeroPage ->
            let b, bus' = Bus.read ctx.Bus operandPc
            ok { ctx with Bus = bus' } (uint16 b) 0
        | ZeroPageX ->
            let b, bus' = Bus.read ctx.Bus operandPc
            // ★ゼロページ内で折り返す（0xFF+X が 0x1xx にならず 0x00〜へ回る）。
            ok { ctx with Bus = bus' } (uint16 ((b + ctx.Cpu.X) &&& 0xFFuy)) 0
        | ZeroPageY ->
            let b, bus' = Bus.read ctx.Bus operandPc
            ok { ctx with Bus = bus' } (uint16 ((b + ctx.Cpu.Y) &&& 0xFFuy)) 0
        | Indirect ->
            // JMP ($xxxx)。ポインタを読み、そこから実効アドレスを読む（★$xxFF 折返しバグ）。
            let ctx', ptr = readWord ctx operandPc
            let ctx'', addr = readWordWithBug ctx' ptr
            ok ctx'' addr 0
        | IndirectX ->
            // (zp,X)。ゼロページ内で X を足したアドレスから実効アドレスを読む。
            let b, bus' = Bus.read ctx.Bus operandPc
            let zp = (b + ctx.Cpu.X) &&& 0xFFuy
            let lo, bus'' = Bus.read bus' (uint16 zp)
            let hi, bus''' = Bus.read bus'' (uint16 ((zp + 1uy) &&& 0xFFuy))
            ok { ctx with Bus = bus''' } (uint16 lo ||| (uint16 hi <<< 8)) 0
        | IndirectY ->
            // (zp),Y。ゼロページから実効アドレスを読み、Y を足す（ページ跨ぎで +1 サイクル）。
            let zp, bus' = Bus.read ctx.Bus operandPc
            let lo, bus'' = Bus.read bus' (uint16 zp)
            let hi, bus''' = Bus.read bus'' (uint16 ((zp + 1uy) &&& 0xFFuy))
            let base' = uint16 lo ||| (uint16 hi <<< 8)
            let addr = (base' + uint16 ctx.Cpu.Y) &&& 0xFFFFus
            ok { ctx with Bus = bus''' } addr (pageCrossed base' addr)
        | Relative ->
            let offset, bus' = Bus.read ctx.Bus operandPc
            // Fable JS: 相対分岐先を 16bit に閉じる
            let target = (int operandPc + 1 + int (int8 offset)) &&& 0xFFFF
            ok { ctx with Bus = bus' } (uint16 target) 0
