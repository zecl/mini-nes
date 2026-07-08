module MiniNes.Tests.BusTests

open MiniNes
open FsUnit.Xunit
open Xunit

[<Fact>]
let ``$6000-$7FFF は PRG-RAM として読み書きできる`` () =
    let bus = Bus.initial ()
    let bus = Bus.write bus 0x6000us 0x80uy
    let bus = Bus.write bus 0x6004us 0x41uy
    (fst (Bus.read bus 0x6000us)) |> should equal 0x80uy
    (fst (Bus.read bus 0x6004us)) |> should equal 0x41uy
