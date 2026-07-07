namespace MiniNes.Cpu

open MiniNes

// 命令ごとの実行関数。ctx と解決済み r:AddressResolution を受け、新しい ctx を Result で返す
// 純粋関数。第1部の巨大 match の各ケースが、ここの独立した関数に分解される。
// ★read は MiniNes 順 (値, 新Bus)。Task 1（ch2-1）ではまず Hello,World! が踏むぶんだけ実装し、以降のタスクで命令を足す。
module Execute =
    // 値の Z（ゼロ）と N（bit7）を反映した CpuState を返す共通ヘルパ。
    let private setNZ (cpu: CpuState) (v: byte) =
        let p = StatusFlags.setIf cpu.P StatusFlags.Z (v = 0uy)
        let p = StatusFlags.setIf p StatusFlags.N (v &&& 0x80uy <> 0uy)
        { cpu with P = p }

    let private readAt (ctx: CpuStepContext) (addr: uint16) =
        let v, bus' = Bus.read ctx.Bus addr
        ({ ctx with Bus = bus' }, v)

    let private writeAt (ctx: CpuStepContext) (addr: uint16) (v: byte) =
        { ctx with
            Bus = Bus.write ctx.Bus addr v }

    // ── ロード / ストア ──
    let lda (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', v = readAt ctx r.Address

        Ok
            { ctx' with
                Cpu = setNZ ctx'.Cpu v |> fun c -> { c with A = v } }

    let ldx (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', v = readAt ctx r.Address

        Ok
            { ctx' with
                Cpu = setNZ ctx'.Cpu v |> fun c -> { c with X = v } }

    let sta (ctx: CpuStepContext) (r: AddressResolution) = Ok(writeAt ctx r.Address ctx.Cpu.A)
    let stx (ctx: CpuStepContext) (r: AddressResolution) = Ok(writeAt ctx r.Address ctx.Cpu.X)

    let ldy (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', v = readAt ctx r.Address

        Ok
            { ctx' with
                Cpu = setNZ ctx'.Cpu v |> fun c -> { c with Y = v } }

    let sty (ctx: CpuStepContext) (r: AddressResolution) = Ok(writeAt ctx r.Address ctx.Cpu.Y)

    // ── 転送（レジスタ間）。転送先の値で Z/N 更新。ただし TXS はフラグ不変（別途 Task 1）──
    let tax ctx _ =
        Ok
            { ctx with
                Cpu = setNZ ctx.Cpu ctx.Cpu.A |> fun c -> { c with X = ctx.Cpu.A } }

    let tay ctx _ =
        Ok
            { ctx with
                Cpu = setNZ ctx.Cpu ctx.Cpu.A |> fun c -> { c with Y = ctx.Cpu.A } }

    let txa ctx _ =
        Ok
            { ctx with
                Cpu = setNZ ctx.Cpu ctx.Cpu.X |> fun c -> { c with A = ctx.Cpu.X } }

    let tya ctx _ =
        Ok
            { ctx with
                Cpu = setNZ ctx.Cpu ctx.Cpu.Y |> fun c -> { c with A = ctx.Cpu.Y } }

    let tsx ctx _ =
        Ok
            { ctx with
                Cpu = setNZ ctx.Cpu ctx.Cpu.SP |> fun c -> { c with X = ctx.Cpu.SP } }

    // ── フラグ set/clear ──
    let clc ctx _ =
        Ok
            { ctx with
                Cpu =
                    { ctx.Cpu with
                        P = StatusFlags.clear ctx.Cpu.P StatusFlags.C } }

    let sec ctx _ =
        Ok
            { ctx with
                Cpu =
                    { ctx.Cpu with
                        P = StatusFlags.set ctx.Cpu.P StatusFlags.C } }

    let cli ctx _ =
        Ok
            { ctx with
                Cpu =
                    { ctx.Cpu with
                        P = StatusFlags.clear ctx.Cpu.P StatusFlags.I } }

    let sed ctx _ =
        Ok
            { ctx with
                Cpu =
                    { ctx.Cpu with
                        P = StatusFlags.set ctx.Cpu.P StatusFlags.D } }

    let clv ctx _ =
        Ok
            { ctx with
                Cpu =
                    { ctx.Cpu with
                        P = StatusFlags.clear ctx.Cpu.P StatusFlags.V } }

    // NOP: 何もしない。
    let nop ctx _ = Ok ctx

    // ── レジスタ操作 ──
    let inx (ctx: CpuStepContext) (_: AddressResolution) =
        // 6502 の byte 加算は 0xFF で折り返す（.NET の byte 演算がそのまま折返す）。
        let x = ctx.Cpu.X + 1uy

        Ok
            { ctx with
                Cpu = setNZ ctx.Cpu x |> fun c -> { c with X = x } }

    let txs (ctx: CpuStepContext) (_: AddressResolution) =
        Ok
            { ctx with
                Cpu = { ctx.Cpu with SP = ctx.Cpu.X } } // TXS はフラグ不変

    // ── フラグ操作 ──
    let sei (ctx: CpuStepContext) (_: AddressResolution) =
        Ok
            { ctx with
                Cpu =
                    { ctx.Cpu with
                        P = StatusFlags.set ctx.Cpu.P StatusFlags.I } }

    let cld (ctx: CpuStepContext) (_: AddressResolution) =
        Ok
            { ctx with
                Cpu =
                    { ctx.Cpu with
                        P = StatusFlags.clear ctx.Cpu.P StatusFlags.D } }

    // BIT abs: N=M7, V=M6, Z=(A&M)=0
    let bit (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', m = readAt ctx r.Address
        let p = StatusFlags.setIf ctx'.Cpu.P StatusFlags.Z (ctx'.Cpu.A &&& m = 0uy)
        let p = StatusFlags.setIf p StatusFlags.N (m &&& 0x80uy <> 0uy)
        let p = StatusFlags.setIf p StatusFlags.V (m &&& 0x40uy <> 0uy)

        Ok
            { ctx' with
                Cpu = { ctx'.Cpu with P = p } }

    // CPX: X と M を比較（C=X>=M, Z=X=M, N=(X-M)#7）
    let cpx (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', m = readAt ctx r.Address
        let x = ctx'.Cpu.X
        let p = StatusFlags.setIf ctx'.Cpu.P StatusFlags.C (x >= m)
        let p = StatusFlags.setIf p StatusFlags.Z (x = m)
        let p = StatusFlags.setIf p StatusFlags.N ((x - m) &&& 0x80uy <> 0uy)

        Ok
            { ctx' with
                Cpu = { ctx'.Cpu with P = p } }

    // ── 演算（加減算） ──
    // ADC: A = A + M + C。★V（符号付きオーバーフロー）= (A^r)&(M^r)&0x80、C = 結果>0xFF。
    let adc (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', m = readAt ctx r.Address
        let cpu = ctx'.Cpu
        let c = if StatusFlags.isSet cpu.P StatusFlags.C then 1 else 0
        let sum = int cpu.A + int m + c
        let result = byte sum
        let v = ((cpu.A ^^^ result) &&& (m ^^^ result) &&& 0x80uy) <> 0uy
        let p = StatusFlags.setIf cpu.P StatusFlags.C (sum > 0xFF)
        let p = StatusFlags.setIf p StatusFlags.V v
        let p = StatusFlags.setIf p StatusFlags.N (result &&& 0x80uy <> 0uy)
        let p = StatusFlags.setIf p StatusFlags.Z (result = 0uy)

        Ok
            { ctx' with
                Cpu = { cpu with A = result; P = p } }

    // SBC = ADC(~M)（お手本と同じ形）。V = (A^r)&(mInv^r)&0x80、C = 結果>0xFF（借りが無い）。
    let sbc (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', m = readAt ctx r.Address
        let cpu = ctx'.Cpu
        let mInv = ~~~m
        let c = if StatusFlags.isSet cpu.P StatusFlags.C then 1 else 0
        let sum = int cpu.A + int mInv + c
        let result = byte sum
        let v = ((cpu.A ^^^ result) &&& (mInv ^^^ result) &&& 0x80uy) <> 0uy
        let p = StatusFlags.setIf cpu.P StatusFlags.C (sum > 0xFF)
        let p = StatusFlags.setIf p StatusFlags.V v
        let p = StatusFlags.setIf p StatusFlags.N (result &&& 0x80uy <> 0uy)
        let p = StatusFlags.setIf p StatusFlags.Z (result = 0uy)

        Ok
            { ctx' with
                Cpu = { cpu with A = result; P = p } }

    // ── 論理（A と M） ──
    let private logic (f: byte -> byte -> byte) (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', m = readAt ctx r.Address
        let a = f ctx'.Cpu.A m

        Ok
            { ctx' with
                Cpu = setNZ ctx'.Cpu a |> fun c -> { c with A = a } }

    let andOp ctx r = logic (&&&) ctx r
    let ora ctx r = logic (|||) ctx r
    let eor ctx r = logic (^^^) ctx r

    // ── 比較（A/X/Y と M）: C=reg>=M, Z=reg=M, N=(reg-M) の bit7 ──
    let private cmpReg (reg: byte) (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', m = readAt ctx r.Address
        let result = int reg - int m
        let p = StatusFlags.setIf ctx'.Cpu.P StatusFlags.C (reg >= m)
        let p = StatusFlags.setIf p StatusFlags.Z (reg = m)
        let p = StatusFlags.setIf p StatusFlags.N (result &&& 0x80 <> 0)

        Ok
            { ctx' with
                Cpu = { ctx'.Cpu with P = p } }

    let cmp ctx r = cmpReg ctx.Cpu.A ctx r
    let cpy ctx r = cmpReg ctx.Cpu.Y ctx r

    // ── インクリメント / デクリメント ──
    let inc (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', m = readAt ctx r.Address
        let v = m + 1uy // 6502 の byte 加算は 0xFF で折り返す
        let ctx'' = writeAt ctx' r.Address v
        Ok { ctx'' with Cpu = setNZ ctx''.Cpu v }

    let dec (ctx: CpuStepContext) (r: AddressResolution) =
        let ctx', m = readAt ctx r.Address
        let v = m - 1uy // 6502 の byte 減算は 0x00 で折り返す
        let ctx'' = writeAt ctx' r.Address v
        Ok { ctx'' with Cpu = setNZ ctx''.Cpu v }

    let iny ctx _ =
        let v = ctx.Cpu.Y + 1uy

        Ok
            { ctx with
                Cpu = setNZ ctx.Cpu v |> fun c -> { c with Y = v } }

    let dex ctx _ =
        let v = ctx.Cpu.X - 1uy

        Ok
            { ctx with
                Cpu = setNZ ctx.Cpu v |> fun c -> { c with X = v } }

    let dey ctx _ =
        let v = ctx.Cpu.Y - 1uy

        Ok
            { ctx with
                Cpu = setNZ ctx.Cpu v |> fun c -> { c with Y = v } }

    // ── シフト / ローテート ──
    // ビット演算本体（値, キャリー入力 → 新値, キャリー出力）。
    let private shl (v: byte) = (v <<< 1, v &&& 0x80uy <> 0uy)
    let private shr (v: byte) = (v >>> 1, v &&& 0x01uy <> 0uy)

    let private rolBit (v: byte) (cin: bool) =
        ((v <<< 1) ||| (if cin then 1uy else 0uy), v &&& 0x80uy <> 0uy)

    let private rorBit (v: byte) (cin: bool) =
        ((v >>> 1) ||| (if cin then 0x80uy else 0uy), v &&& 0x01uy <> 0uy)

    // Accumulator 版: A を変換して C/Z/N 更新。
    let private rmwA (op: byte -> bool -> byte * bool) ctx =
        let cin = StatusFlags.isSet ctx.Cpu.P StatusFlags.C
        let v, cout = op ctx.Cpu.A cin
        let p = StatusFlags.setIf ctx.Cpu.P StatusFlags.C cout

        Ok
            { ctx with
                Cpu = setNZ { ctx.Cpu with A = v; P = p } v }

    // メモリ RMW 版: read → 変換 → write → C/Z/N 更新。
    let private rmwMem (op: byte -> bool -> byte * bool) ctx (r: AddressResolution) =
        let ctx', m = readAt ctx r.Address
        let cin = StatusFlags.isSet ctx'.Cpu.P StatusFlags.C
        let v, cout = op m cin
        let ctx'' = writeAt ctx' r.Address v
        let p = StatusFlags.setIf ctx''.Cpu.P StatusFlags.C cout

        Ok
            { ctx'' with
                Cpu = setNZ { ctx''.Cpu with P = p } v }

    // ASL/LSR は キャリー入力を無視するアダプタ。ROL/ROR は cin を使う。
    let aslA ctx _ = rmwA (fun v _ -> shl v) ctx
    let aslM ctx r = rmwMem (fun v _ -> shl v) ctx r
    let lsrA ctx _ = rmwA (fun v _ -> shr v) ctx
    let lsrM ctx r = rmwMem (fun v _ -> shr v) ctx r
    let rolA ctx _ = rmwA rolBit ctx
    let rolM ctx r = rmwMem rolBit ctx r
    let rorA ctx _ = rmwA rorBit ctx
    let rorM ctx r = rmwMem rorBit ctx r

    // ── 分岐 ──
    // 分岐成立なら PC を r.Address へ。成立で +1 サイクル、さらにページ跨ぎで +1。
    let branchIf (cond: bool) (ctx: CpuStepContext) (r: AddressResolution) =
        if cond then
            let extra =
                1UL
                + (if (ctx.Cpu.PC &&& 0xFF00us) <> (r.Address &&& 0xFF00us) then
                       1UL
                   else
                       0UL)

            Ok
                { ctx with
                    Cpu =
                        { ctx.Cpu with
                            PC = r.Address
                            Cycles = ctx.Cpu.Cycles + extra } }
        else
            Ok ctx

    // 分岐命令ごとに条件（フラグ）を閉じ込める。★分岐可否は ctx.Cpu.P を見て決める。
    let bpl ctx r =
        branchIf (not (StatusFlags.isSet ctx.Cpu.P StatusFlags.N)) ctx r

    let bne ctx r =
        branchIf (not (StatusFlags.isSet ctx.Cpu.P StatusFlags.Z)) ctx r

    let beq ctx r =
        branchIf (StatusFlags.isSet ctx.Cpu.P StatusFlags.Z) ctx r

    let bmi ctx r =
        branchIf (StatusFlags.isSet ctx.Cpu.P StatusFlags.N) ctx r

    let bvc ctx r =
        branchIf (not (StatusFlags.isSet ctx.Cpu.P StatusFlags.V)) ctx r

    let bvs ctx r =
        branchIf (StatusFlags.isSet ctx.Cpu.P StatusFlags.V) ctx r

    let bcc ctx r =
        branchIf (not (StatusFlags.isSet ctx.Cpu.P StatusFlags.C)) ctx r

    let bcs ctx r =
        branchIf (StatusFlags.isSet ctx.Cpu.P StatusFlags.C) ctx r

    // ── ジャンプ ──
    let jmp (ctx: CpuStepContext) (r: AddressResolution) =
        Ok
            { ctx with
                Cpu = { ctx.Cpu with PC = r.Address } }
