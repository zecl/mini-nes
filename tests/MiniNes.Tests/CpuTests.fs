module MiniNes.Tests.CpuTests

open Xunit
open FsUnit.Xunit
open MiniNes

[<Fact>]
let ``土台ビルド確認`` () =
    Assert.True(true)

[<Fact>]
let ``初期状態のSPは0xFD`` () =
    let cpu = Cpu.initial ()
    cpu.SP |> should equal 0xFDuy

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

// 小さなプログラムを RAM に置いて実行する。cpu と bus を返す。
// ★step は新しい cpu を返すので、テストは let cpu, bus = Cpu.step cpu bus で受け直す。
let private loadAndRun (bytes: byte list) =
    let cpu = Cpu.initial ()
    let bus = Bus.initial ()
    bytes |> List.iteri (fun i b -> bus.Ram.[i] <- b)
    { cpu with PC = 0us }, bus

[<Fact>]
let ``LDA即値でAとZ_Nフラグが入る`` () =
    let cpu, bus = loadAndRun [ 0xA9uy; 0x00uy ] // LDA #$00
    let cpu, bus = Cpu.step cpu bus
    cpu.A |> should equal 0x00uy
    (cpu.P &&& 0x02uy) |> should equal 0x02uy // Z=1

[<Fact>]
let ``LDX即値__STX_absで書ける`` () =
    let cpu, bus = loadAndRun [ 0xA2uy; 0xFFuy; 0x8Euy; 0x10uy; 0x00uy ] // LDX #$FF; STX $0010
    let cpu, bus = Cpu.step cpu bus
    let cpu, bus = Cpu.step cpu bus
    fst (Bus.read bus 0x0010us) |> should equal 0xFFuy

[<Fact>]
let ``BNEはZ=0で分岐する`` () =
    let cpu, bus = loadAndRun [ 0xA9uy; 0x01uy; 0xD0uy; 0x02uy ] // LDA #$01(Z=0); BNE +2
    let cpu, bus = Cpu.step cpu bus // LDA #$01 → Z=0
    let pcBefore = cpu.PC
    let cpu, bus = Cpu.step cpu bus // BNE +2
    cpu.PC |> should equal (pcBefore + 2us + 2us) // オペランド2 + 分岐先2

[<Fact>]
let ``LDA_absXはX番目の要素を読む`` () =
    let cpu, bus = loadAndRun [ 0xA2uy; 0x02uy; 0xBDuy; 0x10uy; 0x00uy ] // LDX #$02; LDA $0010,X
    bus.Ram.[0x12] <- 0x99uy
    let cpu, bus = Cpu.step cpu bus
    let cpu, bus = Cpu.step cpu bus
    cpu.A |> should equal 0x99uy

[<Fact>]
let ``CPXは等値でZとCを立てる`` () =
    let cpu, bus = loadAndRun [ 0xA2uy; 0x20uy; 0xE0uy; 0x20uy ] // LDX #$20; CPX #$20
    let cpu, bus = Cpu.step cpu bus
    let cpu, bus = Cpu.step cpu bus
    (cpu.P &&& 0x02uy) |> should equal 0x02uy // Z=1
    (cpu.P &&& 0x01uy) |> should equal 0x01uy // C=1
