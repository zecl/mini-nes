namespace MiniNes.Ppu

open MiniNes.Cartridge

// BG（背景）描画。Task 1 では第1部の一発描画を PpuMemory 経由へ移すだけ。
// loopy スクロール・属性テーブル・per-scanline 描画は ch3-3/ch3-4 で足す。
module PpuBackground =

    // 垂直スクロール成分を t → v にコピー（VBlank 終了時に実行）。ch3-1 の applyPreRender が使う。
    // Fable JS: ~~~ が 32bit NOT になるため 0xFFFF で閉じる（.NET では冗長＝no-op）
    let copyVertical (v: uint16) (t: uint16) : uint16 =
        (v &&& (~~~0x7BE0us &&& 0xFFFFus)) ||| (t &&& 0x7BE0us)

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
        if v &&& 0x001Fus = 0x001Fus then
            (v &&& (~~~0x001Fus &&& 0xFFFFus)) ^^^ 0x0400us
        else
            (v + 1us) &&& 0xFFFFus

    // fine Y を+1、7 で折返して coarse Y を+1（29 で NT 垂直反転、31 は素通り）。
    let incrementFineY (v: uint16) : uint16 =
        if v &&& 0x7000us <> 0x7000us then
            (v + 0x1000us) &&& 0xFFFFus
        else
            let v' = v &&& (~~~0x7000us &&& 0xFFFFus)
            let cy = coarseY v'

            if cy = 29 then
                (v' &&& (~~~0x03E0us &&& 0xFFFFus)) ^^^ 0x0800us
            elif cy = 31 then
                v' &&& (~~~0x03E0us &&& 0xFFFFus)
            else
                (v' + 0x0020us) &&& 0xFFFFus

    // 水平スクロール成分を t → v にコピー（各可視ラインの cycle 257 で実行・ch3-4）。
    let copyHorizontal (v: uint16) (t: uint16) : uint16 =
        (v &&& (~~~0x041Fus &&& 0xFFFFus)) ||| (t &&& 0x041Fus)

    // 1 スキャンラインの BG 描画（33 タイル fetch → fineX ずらして 256px 切り出し）。
    let renderScanline (state: PpuState) (cart: Cartridge) : PpuState =
        let baseIdx = state.Scanline * 256
        let bgColor = Palette.nesColors.[int (PpuMemory.read state cart 0x3F00us) &&& 0x3F]

        if state.Mask &&& PpuState.MaskBgEnable = 0uy then
            for px in 0..255 do
                state.FrameBuffer.[baseIdx + px] <- bgColor
                state.BgLine.[px] <- 0uy
            state
        else
            let ctrl = state.Ctrl
            let fineX = int state.X
            let mutable v = copyHorizontal state.V state.T
            let srcColorBit = Array.zeroCreate<byte> (33 * 8)
            let srcPal = Array.zeroCreate<byte> (33 * 8)

            for tile in 0..32 do
                let tileIdx = PpuMemory.read state cart (nametableAddr v)
                let pal = attributePalette v (PpuMemory.read state cart (attributeAddr v))
                let row = fineY v
                let lo = PpuMemory.read state cart (patternRowAddr ctrl tileIdx row 0)
                let hi = PpuMemory.read state cart (patternRowAddr ctrl tileIdx row 1)
                for bit in 0..7 do
                    let shift = 7 - bit
                    let colorBit = ((int lo >>> shift) &&& 1) ||| (((int hi >>> shift) &&& 1) <<< 1)
                    srcColorBit.[tile * 8 + bit] <- byte colorBit
                    srcPal.[tile * 8 + bit] <- pal
                v <- incrementCoarseX v

            for px in 0..255 do
                let s = px + fineX
                let colorBit = int srcColorBit.[s]
                let pal = int srcPal.[s]
                let argb =
                    if colorBit = 0 then bgColor
                    else Palette.nesColors.[int (PpuMemory.read state cart (0x3F00us + uint16 (pal * 4 + colorBit))) &&& 0x3F]
                state.BgLine.[px] <- byte colorBit
                if px < 8 && state.Mask &&& PpuState.MaskBgLeftClip = 0uy then
                    state.FrameBuffer.[baseIdx + px] <- bgColor
                else
                    state.FrameBuffer.[baseIdx + px] <- argb

            { state with V = incrementFineY v }
