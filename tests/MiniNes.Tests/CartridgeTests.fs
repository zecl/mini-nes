module MiniNes.Tests.CartridgeTests

open MiniNes
open FsUnit.Xunit
open Xunit

let private header prg chr =
    [| 0x4Euy
       0x45uy
       0x53uy
       0x1Auy
       byte prg
       byte chr
       0uy
       0uy
       0uy
       0uy
       0uy
       0uy
       0uy
       0uy
       0uy
       0uy |]

[<Fact>]
let ``iNESヘッダからPRG_CHRサイズを読む`` () =
    let rom = Array.append (header 1 1) (Array.zeroCreate (16384 + 8192))
    let cart = Cartridge.parseINes rom
    cart.Prg.Length |> should equal 16384
    cart.Chr.Length |> should equal 8192
    cart.Mapper |> should equal 0

[<Fact>]
let ``不正なマジックは例外`` () =
    (fun () -> Cartridge.parseINes (Array.zeroCreate 16) |> ignore)
    |> should throw typeof<System.Exception>
