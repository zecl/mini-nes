module MiniNes.Tests.PpuBackgroundTests

open MiniNes.Ppu
open MiniNes.Cartridge
open FsUnit.Xunit
open Xunit

// タイル1の row0 が全ビット colorBit=1（lo=0xFF, hi=0x00）になる CHR を作る。
let private cartWithTile1 () : Cartridge =
    let chr = Array.zeroCreate 0x2000
    chr.[16] <- 0xFFuy // タイル1 plane0 row0（$0010）
    { Prg = Array.zeroCreate 0x8000; Chr = chr; Mapper = 0; Mirror = Horizontal; ChrIsRam = false }

[<Fact>]
let ``renderScanline は BG 有効時にタイルを FrameBuffer へ描く`` () =
    let cart = cartWithTile1 ()
    let ppu = { Ppu.create () with Mask = PpuState.MaskBgEnable ||| PpuState.MaskBgLeftClip }
    // ネームテーブル先頭にタイル番号 1、パレット $3F01 に色 0x21（青系）。
    ppu.Vram.[0] <- 0x01uy
    ppu.Palette.[1] <- 0x21uy
    let ppu = PpuBackground.renderScanline ppu cart
    // 左上ピクセル（colorBit=1）は Palette.nesColors.[0x21]。
    ppu.FrameBuffer.[0] |> should equal Palette.nesColors.[0x21]
    ppu.BgLine.[0] |> should equal 1uy // 不透明

[<Fact>]
let ``renderScanline は BG 無効時に背景色で埋め BgLine 透明`` () =
    let cart = cartWithTile1 ()
    let ppu = Ppu.create () // Mask=0（BG 無効）
    ppu.Palette.[0] <- 0x0Fuy // 背景色 $3F00 = 黒
    let ppu = PpuBackground.renderScanline ppu cart
    ppu.FrameBuffer.[0] |> should equal Palette.nesColors.[0x0F]
    ppu.BgLine.[0] |> should equal 0uy
