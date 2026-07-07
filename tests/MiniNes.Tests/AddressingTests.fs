module MiniNes.Tests.AddressingTests

open Xunit
open FsUnit.Xunit
open MiniNes
open MiniNes.Cpu

// アドレッシングモードの解決を、RAM に直接オペランドを置いて検証する。
// 折返し・ページクロス・$xxFF バグといった 6502 の細かい挙動を固定する。

// RAM に (アドレス, 値) を書いた最小 ctx を作る。
let private ctxWith (ram: (uint16 * byte) list) (cpu: CpuState) : CpuStepContext =
    let bus = Bus.initial ()
    ram |> List.iter (fun (a, v) -> bus.Ram.[int a] <- v)
    { Cpu = cpu; Bus = bus }

let private resolveOk ctx operandPc mode =
    match Addressing.resolve ctx operandPc mode with
    | Ok(_, r) -> r
    | Error e -> failwithf "resolve error: %A" e

[<Fact>]
let ``Immediate は operandPc をそのままアドレスにする`` () =
    let ctx = ctxWith [] CpuState.initial
    (resolveOk ctx 0x0005us Immediate).Address |> should equal 0x0005us

[<Fact>]
let ``ZeroPageX は 0xFF 折返しでゼロページ内に収まる`` () =
    // operand=0xFF, X=0x02 → (0xFF+0x02)&0xFF = 0x01
    let ctx = ctxWith [ (0x0000us, 0xFFuy) ] { CpuState.initial with X = 0x02uy }
    (resolveOk ctx 0x0000us ZeroPageX).Address |> should equal 0x0001us

[<Fact>]
let ``AbsoluteX はページクロスで ExtraCycles=1`` () =
    // base=$01FF, X=1 → $0200（ページ跨ぎ）
    let ctx = ctxWith [ (0x0000us, 0xFFuy); (0x0001us, 0x01uy) ] { CpuState.initial with X = 0x01uy }
    let r = resolveOk ctx 0x0000us AbsoluteX
    r.Address |> should equal 0x0200us
    r.ExtraCycles |> should equal 1

[<Fact>]
let ``AbsoluteX はページ内なら ExtraCycles=0`` () =
    // base=$0100, X=1 → $0101（同ページ）
    let ctx = ctxWith [ (0x0000us, 0x00uy); (0x0001us, 0x01uy) ] { CpuState.initial with X = 0x01uy }
    (resolveOk ctx 0x0000us AbsoluteX).ExtraCycles |> should equal 0

[<Fact>]
let ``Indirect は $xxFF ページ境界の折返しバグを再現する`` () =
    // ptr=$02FF。lo=[$02FF], hi=[$0200]（$0300 でなく）。
    let ctx =
        ctxWith [ (0x0000us, 0xFFuy); (0x0001us, 0x02uy); (0x02FFus, 0x34uy); (0x0200us, 0x12uy) ] CpuState.initial

    (resolveOk ctx 0x0000us Indirect).Address |> should equal 0x1234us

[<Fact>]
let ``IndirectX はゼロページ内で X を足して実効アドレスを読む`` () =
    // operand=0x10, X=0x04 → zp=0x14。[$14]=0x00, [$15]=0x30 → $3000
    let ctx =
        ctxWith [ (0x0000us, 0x10uy); (0x0014us, 0x00uy); (0x0015us, 0x30uy) ] { CpuState.initial with X = 0x04uy }

    (resolveOk ctx 0x0000us IndirectX).Address |> should equal 0x3000us

[<Fact>]
let ``IndirectY はゼロページから読んだアドレスに Y を足す`` () =
    // operand=0x10。[$10]=0xFF, [$11]=0x02 → base=$02FF。Y=1 → $0300（ページ跨ぎ）
    let ctx =
        ctxWith [ (0x0000us, 0x10uy); (0x0010us, 0xFFuy); (0x0011us, 0x02uy) ] { CpuState.initial with Y = 0x01uy }

    let r = resolveOk ctx 0x0000us IndirectY
    r.Address |> should equal 0x0300us
    r.ExtraCycles |> should equal 1
