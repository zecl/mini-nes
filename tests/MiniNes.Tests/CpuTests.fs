module MiniNes.Tests.CpuTests

open Xunit
open FsUnit.Xunit
open MiniNes
open MiniNes.Cpu

// 第2部でお手本構造へリファクタした後の CPU（Cpu.step は CpuStepContext を受け Result を返す）を
// 検証する。第1部の18命令が同じ振る舞いを保つことが、二度触りリファクタの安全網。

[<Fact>]
let ``土台ビルド確認`` () = Assert.True(true)

[<Fact>]
let ``初期状態のSPは0xFD`` () = CpuState.initial.SP |> should equal 0xFDuy

[<Fact>]
let ``RAMは書いた値を読み戻せる`` () =
    let bus = Bus.initial ()
    let bus = Bus.write bus 0x0000us 0x42uy
    fst (Bus.read bus 0x0000us) |> should equal 0x42uy

[<Fact>]
let ``RAMは0x0800で$0000へミラーする`` () =
    let bus = Bus.initial ()
    let bus = Bus.write bus 0x0000us 0x37uy
    fst (Bus.read bus 0x0800us) |> should equal 0x37uy

// 小さなプログラムを RAM に置いた CpuStepContext を作る（PC=0 から実行）。
let private loadCtx (bytes: byte list) : CpuStepContext =
    let bus = Bus.initial ()
    bytes |> List.iteri (fun i b -> bus.Ram.[i] <- b)
    { Cpu = { CpuState.initial with PC = 0us }; Bus = bus }

// 1 命令 step して新 ctx を返す（エラーは失敗）。
let private stepOk (ctx: CpuStepContext) : CpuStepContext =
    match Cpu.step ctx with
    | Ok c -> c
    | Error e -> failwithf "step error: %A" e

[<Fact>]
let ``LDA即値でAとZ_Nフラグが入る`` () =
    let ctx = loadCtx [ 0xA9uy; 0x00uy ] // LDA #$00
    let ctx = stepOk ctx
    ctx.Cpu.A |> should equal 0x00uy
    (ctx.Cpu.P &&& 0x02uy) |> should equal 0x02uy // Z=1

[<Fact>]
let ``LDX即値__STX_absで書ける`` () =
    let ctx = loadCtx [ 0xA2uy; 0xFFuy; 0x8Euy; 0x10uy; 0x00uy ] // LDX #$FF; STX $0010
    let ctx = stepOk ctx |> stepOk
    fst (Bus.read ctx.Bus 0x0010us) |> should equal 0xFFuy

[<Fact>]
let ``BNEはZ=0で分岐する`` () =
    let ctx = loadCtx [ 0xA9uy; 0x01uy; 0xD0uy; 0x02uy ] // LDA #$01(Z=0); BNE +2
    let ctx = stepOk ctx // LDA #$01 → Z=0
    let pcBefore = ctx.Cpu.PC
    let ctx = stepOk ctx // BNE +2
    ctx.Cpu.PC |> should equal (pcBefore + 2us + 2us) // オペランド2 + 分岐先2

[<Fact>]
let ``LDA_absXはX番目の要素を読む`` () =
    let ctx = loadCtx [ 0xA2uy; 0x02uy; 0xBDuy; 0x10uy; 0x00uy ] // LDX #$02; LDA $0010,X
    ctx.Bus.Ram.[0x12] <- 0x99uy
    let ctx = stepOk ctx |> stepOk
    ctx.Cpu.A |> should equal 0x99uy

[<Fact>]
let ``CPXは等値でZとCを立てる`` () =
    let ctx = loadCtx [ 0xA2uy; 0x20uy; 0xE0uy; 0x20uy ] // LDX #$20; CPX #$20
    let ctx = stepOk ctx |> stepOk
    (ctx.Cpu.P &&& 0x02uy) |> should equal 0x02uy // Z=1
    (ctx.Cpu.P &&& 0x01uy) |> should equal 0x01uy // C=1
