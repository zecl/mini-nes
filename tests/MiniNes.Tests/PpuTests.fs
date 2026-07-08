module MiniNes.Tests.PpuTests

open MiniNes
open MiniNes.Cartridge
open MiniNes.Ppu
open FsUnit.Xunit
open Xunit

// テスト用の最小 NROM cart（CHR-RAM・水平ミラー）。
let private dummyCart () : Cartridge =
    { Prg = Array.zeroCreate 0x8000; Chr = Array.zeroCreate 0x2000
      Mapper = 0; Mirror = Horizontal; ChrIsRam = true }

[<Fact>]
let ``PPUADDR2回書きでVRAMに書ける`` () =
    let cart = dummyCart ()
    let ppu = Ppu.create ()
    let ppu = PpuRegisters.writeReg ppu cart 0x2006us 0x20uy
    let ppu = PpuRegisters.writeReg ppu cart 0x2006us 0x00uy
    let ppu = PpuRegisters.writeReg ppu cart 0x2007us 0x41uy
    ppu.Vram.[0] |> should equal 0x41uy

[<Fact>]
let ``PPUDATA書き込みでアドレスが自動インクリメント`` () =
    let cart = dummyCart ()
    let ppu = Ppu.create ()
    let ppu = PpuRegisters.writeReg ppu cart 0x2006us 0x20uy
    let ppu = PpuRegisters.writeReg ppu cart 0x2006us 0x00uy
    let ppu = PpuRegisters.writeReg ppu cart 0x2007us 0x01uy
    let ppu = PpuRegisters.writeReg ppu cart 0x2007us 0x02uy
    ppu.Vram.[1] |> should equal 0x02uy

[<Fact>]
let ``PPUSTATUS読みでWラッチがリセットされる`` () =
    let ppu = Ppu.create ()
    let ppu = { ppu with W = true }
    let _, ppu = PpuRegisters.readStatus ppu
    ppu.W |> should equal false

// テスト用の最小 NROM cart（CHR-RAM・垂直ミラー）。
let private dummyCartV () : Cartridge =
    { Prg = Array.zeroCreate 0x8000; Chr = Array.zeroCreate 0x2000
      Mapper = 0; Mirror = Vertical; ChrIsRam = true }

[<Fact>]
let ``PPUADDR $2400 書き込みは垂直ミラーで VRAM index 0x400`` () =
    let cart = dummyCartV ()
    let ppu = Ppu.create ()
    let ppu = PpuRegisters.writeReg ppu cart 0x2006us 0x24uy // 上位 $24
    let ppu = PpuRegisters.writeReg ppu cart 0x2006us 0x00uy // 下位 → $2400
    let ppu = PpuRegisters.writeReg ppu cart 0x2007us 0x99uy
    ppu.Vram.[0x400] |> should equal 0x99uy
