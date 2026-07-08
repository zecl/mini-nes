module MiniNes.Tests.PpuMemoryTests

open MiniNes.Ppu
open MiniNes.Cartridge
open FsUnit.Xunit
open Xunit

let private cartH () : Cartridge =
    { Prg = Array.zeroCreate 0x8000; Chr = Array.zeroCreate 0x2000; Mapper = 0; Mirror = Horizontal; ChrIsRam = true }
let private cartV () : Cartridge =
    { Prg = Array.zeroCreate 0x8000; Chr = Array.zeroCreate 0x2000; Mapper = 0; Mirror = Vertical; ChrIsRam = true }

[<Fact>]
let ``パレット $3F10 は $3F00 のミラー`` () =
    let ppu = Ppu.create ()
    let cart = cartH ()
    PpuMemory.write ppu cart 0x3F00us 0x0Fuy
    PpuMemory.read ppu cart 0x3F10us |> should equal 0x0Fuy // $3F10→$3F00

[<Fact>]
let ``水平ミラー: $2000 と $2400 は同じ 1KB(NT0=NT1)`` () =
    let ppu = Ppu.create ()
    let cart = cartH ()
    PpuMemory.write ppu cart 0x2000us 0x11uy
    PpuMemory.write ppu cart 0x2400us 0x22uy
    // 水平: $2000 と $2400 は同じ 1KB（NT0=NT1・両方 index 0）。後書き $2400 が $2000 に反映。
    PpuMemory.read ppu cart 0x2000us |> should equal 0x22uy

[<Fact>]
let ``垂直ミラー: $2000 と $2800 は同じ 1KB(NT0=NT2)`` () =
    let ppu = Ppu.create ()
    let cart = cartV ()
    // 垂直: $2000(index0) と $2800(index0) は同じ 1KB。
    PpuMemory.write ppu cart 0x2800us 0x33uy
    PpuMemory.read ppu cart 0x2000us |> should equal 0x33uy
