namespace MiniNes.Ppu

open MiniNes.Cartridge

// BG（背景）描画。Task 1 では第1部の一発描画を PpuMemory 経由へ移すだけ。
// loopy スクロール・属性テーブル・per-scanline 描画は ch3-3/ch3-4 で足す。
module PpuBackground =

    // 垂直スクロール成分を t → v にコピー（VBlank 終了時に実行）。ch3-1 の applyPreRender が使う。
    let copyVertical (v: uint16) (t: uint16) : uint16 =
        (v &&& ~~~0x7BE0us) ||| (t &&& 0x7BE0us)

    // ネームテーブル $2000 の 32×30 タイルを一発で FrameBuffer に展開する（第1部互換）。
    // 属性は単一パレット固定（背景パレット 0）。スクロール無し。ch3-4 で per-scanline 版に置き換える。
    let renderFrame (ppu: PpuState) (cart: Cartridge) : unit =
        let patBase = if ppu.Ctrl &&& PpuState.CtrlBgPattern <> 0uy then 0x1000us else 0x0000us
        for tileRow in 0..29 do
            for tileCol in 0..31 do
                let tile = uint16 ppu.Vram.[(tileRow * 32 + tileCol) &&& 0x7FF]
                for py in 0..7 do
                    let lo = PpuMemory.read ppu cart (patBase + tile * 16us + uint16 py)
                    let hi = PpuMemory.read ppu cart (patBase + tile * 16us + uint16 py + 8us)
                    for px in 0..7 do
                        let bit = 7 - px
                        let colorIdx = int ((lo >>> bit) &&& 1uy) ||| (int ((hi >>> bit) &&& 1uy) <<< 1)
                        let nesColor = PpuMemory.read ppu cart (0x3F00us + uint16 colorIdx)
                        let argb = Palette.nesColors.[int nesColor &&& 0x3F]
                        ppu.FrameBuffer.[(tileRow * 8 + py) * 256 + (tileCol * 8 + px)] <- argb
