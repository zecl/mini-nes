module MiniNes.Tests.ExecuteBranchTests

open Xunit
open FsUnit.Xunit
open MiniNes
open MiniNes.Cpu

// 分岐・ジャンプ命令を step 経由で検証する（分岐成立の PC 遷移とサイクル加算）。

// RAM にプログラムを置いた ctx（PC=0 開始）。
let private prog (bytes: byte list) (cpu: CpuState) : CpuStepContext =
    let bus = Bus.initial ()
    bytes |> List.iteri (fun i b -> bus.Ram.[i] <- b)
    { Cpu = { cpu with PC = 0us }; Bus = bus }

let private stepOk ctx =
    match Cpu.step ctx with
    | Ok c -> c
    | Error e -> failwithf "%A" e

[<Fact>]
let ``BCS はキャリー成立で分岐する`` () =
    // BCS +2（$B0 $02）。C=1 → PC = 0 + 2(オペランド) + 2(オフセット) = 4
    let ctx = prog [ 0xB0uy; 0x02uy ] { CpuState.initial with P = StatusFlags.U ||| StatusFlags.C }
    (stepOk ctx).Cpu.PC |> should equal 0x0004us

[<Fact>]
let ``BCC はキャリー不成立で分岐する`` () =
    let ctx = prog [ 0x90uy; 0x02uy ] { CpuState.initial with P = StatusFlags.U }
    (stepOk ctx).Cpu.PC |> should equal 0x0004us

[<Fact>]
let ``分岐不成立なら次命令へ進むだけ`` () =
    // BEQ +2 だが Z=0 → 分岐せず PC = 2
    let ctx = prog [ 0xF0uy; 0x02uy ] { CpuState.initial with P = StatusFlags.U }
    let c = stepOk ctx
    c.Cpu.PC |> should equal 0x0002us
    c.Cpu.Cycles |> should equal (7UL + 2UL) // 初期7 + 分岐基本2（成立余剰なし）

[<Fact>]
let ``分岐成立は +1 サイクル`` () =
    let ctx = prog [ 0xB0uy; 0x02uy ] { CpuState.initial with P = StatusFlags.U ||| StatusFlags.C }
    (stepOk ctx).Cpu.Cycles |> should equal (7UL + 2UL + 1UL) // 初期7 + 基本2 + 成立1

[<Fact>]
let ``BMI は N 成立で分岐`` () =
    let ctx = prog [ 0x30uy; 0x02uy ] { CpuState.initial with P = StatusFlags.U ||| StatusFlags.N }
    (stepOk ctx).Cpu.PC |> should equal 0x0004us

[<Fact>]
let ``JMP indirect は $xxFF 折返しバグ込みで飛ぶ`` () =
    // JMP ($02FF)。[$02FF]=0x00, [$0200]=0x03（$0300 でなく）→ $0300 へ
    let bus = Bus.initial ()
    bus.Ram.[0] <- 0x6Cuy
    bus.Ram.[1] <- 0xFFuy
    bus.Ram.[2] <- 0x02uy
    bus.Ram.[0x2FF] <- 0x00uy
    bus.Ram.[0x200] <- 0x03uy
    let ctx = { Cpu = { CpuState.initial with PC = 0us }; Bus = bus }
    (stepOk ctx).Cpu.PC |> should equal 0x0300us
