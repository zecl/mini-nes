module MiniNes.Tests.Sprite0HitTests

open MiniNes.Ppu
open MiniNes.Cartridge
open FsUnit.Xunit
open Xunit

let private cart () : Cartridge =
    let chr = Array.zeroCreate 0x2000
    chr.[16] <- 0xFFuy // タイル1 row0 = colorBit1
    { Prg = Array.zeroCreate 0x8000; Chr = chr; Mapper = 0; Mirror = Horizontal; ChrIsRam = false }

// BG が不透明・スプライト0 が重なる状況を作って hit を確認する。
let private setup () =
    let c = cart ()
    let ppu = { Ppu.create () with Ctrl = 0uy; Mask = PpuState.MaskBgEnable ||| PpuState.MaskSprEnable ||| PpuState.MaskBgLeftClip ||| PpuState.MaskSprLeftClip }
    // スプライト0: Y=10, tile=1, X=0。
    ppu.Oam.[0] <- 10uy; ppu.Oam.[1] <- 1uy; ppu.Oam.[2] <- 0uy; ppu.Oam.[3] <- 0uy
    // BG を不透明にする: BgLine を直接 1 で埋める（renderScanline を通さず hit 条件だけ試す）。
    for i in 0..255 do ppu.BgLine.[i] <- 1uy
    c, ppu

[<Fact>]
let ``スプライト0 と BG の重なりで SpriteZeroHit が立つ`` () =
    let c, ppu = setup ()
    let ppu, slots = PpuSprites.evaluateSprites ppu c 11
    let ppu = PpuSprites.renderSprites ppu c 11 slots
    ppu.Status &&& PpuState.SpriteZeroHit |> should equal PpuState.SpriteZeroHit

[<Fact>]
let ``BG が透明なら sprite0 hit は立たない`` () =
    let c, ppu = setup ()
    for i in 0..255 do ppu.BgLine.[i] <- 0uy // BG 透明
    let ppu, slots = PpuSprites.evaluateSprites ppu c 11
    let ppu = PpuSprites.renderSprites ppu c 11 slots
    ppu.Status &&& PpuState.SpriteZeroHit |> should equal 0uy
