module MiniNes.Tests.PpuSpritesTests

open MiniNes.Ppu
open MiniNes.Cartridge
open FsUnit.Xunit
open Xunit

let private cartWithSpriteTile () : Cartridge =
    let chr = Array.zeroCreate 0x2000
    chr.[16] <- 0xFFuy // タイル1 plane0 row0
    { Prg = Array.zeroCreate 0x8000; Chr = chr; Mapper = 0; Mirror = Horizontal; ChrIsRam = false }

[<Fact>]
let ``evaluateSprites は範囲内スプライトを 1 スロット返す`` () =
    let cart = cartWithSpriteTile ()
    let ppu = { Ppu.create () with Ctrl = 0uy } // 8x8, spr pattern $0000
    ppu.Oam.[0] <- 10uy // Y（表示は Y+1=11 行目から）
    ppu.Oam.[1] <- 1uy // tile
    ppu.Oam.[2] <- 0uy // attr（palette0, 前面, 反転なし）
    ppu.Oam.[3] <- 20uy // X
    let _, slots = PpuSprites.evaluateSprites ppu cart 11
    slots.Length |> should equal 1
    slots.[0].X |> should equal 20

[<Fact>]
let ``renderSprites はスプライト有効時に FrameBuffer へ描く`` () =
    let cart = cartWithSpriteTile ()
    let ppu = { Ppu.create () with Ctrl = 0uy; Mask = PpuState.MaskSprEnable ||| PpuState.MaskSprLeftClip }
    ppu.Oam.[0] <- 10uy; ppu.Oam.[1] <- 1uy; ppu.Oam.[2] <- 0uy; ppu.Oam.[3] <- 0uy // X=0
    ppu.Palette.[0x11] <- 0x21uy // スプライトパレット0 の色1（$3F11）
    let ppu, slots = PpuSprites.evaluateSprites ppu cart 11
    let ppu = PpuSprites.renderSprites ppu cart 11 slots
    // scanline 11 の左上（X=0, colorBit=1）はスプライト色。
    ppu.FrameBuffer.[11 * 256 + 0] |> should equal Palette.nesColors.[0x21]
