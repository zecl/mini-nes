namespace MiniNes.Ppu

open MiniNes.Cartridge

// BG（背景）描画。Task 1 では第1部の一発描画を PpuMemory 経由へ移すだけ。
// loopy スクロール・属性テーブル・per-scanline 描画は ch3-3/ch3-4 で足す。
module PpuBackground =

    // 垂直スクロール成分を t → v にコピー（VBlank 終了時に実行）。ch3-1 の applyPreRender が使う。
    let copyVertical (v: uint16) (t: uint16) : uint16 =
        (v &&& ~~~0x7BE0us) ||| (t &&& 0x7BE0us)

    // --- loopy 補助（v/t アドレスの各フィールド分解・パターン/ネームテーブル/属性アドレス導出）---
    let coarseX (v: uint16) = int (v &&& 0x001Fus)
    let coarseY (v: uint16) = int ((v &&& 0x03E0us) >>> 5)
    let fineY (v: uint16) = int ((v &&& 0x7000us) >>> 12)

    let nametableAddr (v: uint16) : uint16 = 0x2000us ||| (v &&& 0x0FFFus)

    let attributeAddr (v: uint16) : uint16 =
        0x23C0us ||| (v &&& 0x0C00us) ||| ((v >>> 4) &&& 0x0038us) ||| ((v >>> 2) &&& 0x0007us)

    let attributePalette (v: uint16) (attrByte: byte) : byte =
        let shift = ((coarseY v &&& 2) <<< 1) ||| (coarseX v &&& 2)
        (attrByte >>> shift) &&& 0x03uy

    let private bgPatternBase (ctrl: byte) : uint16 =
        if ctrl &&& PpuState.CtrlBgPattern <> 0uy then 0x1000us else 0x0000us

    let patternRowAddr (ctrl: byte) (tileIndex: byte) (row: int) (plane: int) : uint16 =
        bgPatternBase ctrl ||| (uint16 tileIndex <<< 4) ||| uint16 (row + plane * 8)

    // coarse X を+1、31 で 0 に折返し NT 水平ビット(bit10)を反転。
    let incrementCoarseX (v: uint16) : uint16 =
        if v &&& 0x001Fus = 0x001Fus then (v &&& ~~~0x001Fus) ^^^ 0x0400us else v + 1us

    // fine Y を+1、7 で折返して coarse Y を+1（29 で NT 垂直反転、31 は素通り）。
    let incrementFineY (v: uint16) : uint16 =
        if v &&& 0x7000us <> 0x7000us then v + 0x1000us
        else
            let v' = v &&& ~~~0x7000us
            let cy = coarseY v'
            if cy = 29 then (v' &&& ~~~0x03E0us) ^^^ 0x0800us
            elif cy = 31 then v' &&& ~~~0x03E0us
            else v' + 0x0020us

    // 水平スクロール成分を t → v にコピー（各可視ラインの cycle 257 で実行・ch3-4）。
    let copyHorizontal (v: uint16) (t: uint16) : uint16 =
        (v &&& ~~~0x041Fus) ||| (t &&& 0x041Fus)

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
