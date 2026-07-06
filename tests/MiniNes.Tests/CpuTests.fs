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
    Bus.write bus 0x0000us 0x42uy
    Bus.read bus 0x0000us |> should equal 0x42uy

[<Fact>]
let ``RAMは0x0800で$0000へミラーする`` () =
    let bus = Bus.initial ()
    Bus.write bus 0x0000us 0x37uy
    Bus.read bus 0x0800us |> should equal 0x37uy
