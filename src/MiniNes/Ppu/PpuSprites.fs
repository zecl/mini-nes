namespace MiniNes.Ppu

open MiniNes.Cartridge

// スプライト描画。評価・フェッチ・描画をスキャンライン単位でまとめて処理（範囲 A の近似）。
module PpuSprites =
    [<Literal>]
    let private OamY = 0
    [<Literal>]
    let private OamTile = 1
    [<Literal>]
    let private OamAttr = 2
    [<Literal>]
    let private OamX = 3
    [<Literal>]
    let AttrPalette = 0x03uy
    [<Literal>]
    let AttrPriority = 0x20uy // 0=BG前面, 1=BG背面
    [<Literal>]
    let AttrFlipH = 0x40uy
    [<Literal>]
    let AttrFlipV = 0x80uy

    let private is8x16 (ctrl: byte) = ctrl &&& PpuState.CtrlSpriteSize <> 0uy
    let spriteHeight (ctrl: byte) = if is8x16 ctrl then 16 else 8

    let private reverseBits (b: byte) : byte =
        let mutable x = b
        x <- ((x &&& 0xF0uy) >>> 4) ||| ((x &&& 0x0Fuy) <<< 4)
        x <- ((x &&& 0xCCuy) >>> 2) ||| ((x &&& 0x33uy) <<< 2)
        x <- ((x &&& 0xAAuy) >>> 1) ||| ((x &&& 0x55uy) <<< 1)
        x

    let spritePatternAddr (ctrl: byte) (tile: byte) (row: int) (plane: int) : uint16 =
        if is8x16 ctrl then
            let tableBase = if tile &&& 0x01uy <> 0uy then 0x1000us else 0x0000us
            let topTile = tile &&& 0xFEuy
            if row < 8 then tableBase ||| (uint16 topTile <<< 4) ||| uint16 (row + plane * 8)
            else tableBase ||| (uint16 (topTile + 1uy) <<< 4) ||| uint16 (row - 8 + plane * 8)
        else
            let tableBase = if ctrl &&& PpuState.CtrlSpritePattern <> 0uy then 0x1000us else 0x0000us
            tableBase ||| (uint16 tile <<< 4) ||| uint16 (row + plane * 8)

    type SpriteSlot =
        { X: int; Lo: byte; Hi: byte; Palette: byte; BehindBg: bool; OamIdx: int }

    let evaluateSprites (state: PpuState) (cart: Cartridge) (scanline: int) : PpuState * SpriteSlot[] =
        let ctrl = state.Ctrl
        let height = spriteHeight ctrl
        let oam = state.Oam
        let inRange =
            [ 0..63 ]
            |> List.choose (fun i ->
                let sprY = int oam.[i * 4 + OamY] + 1
                let row = scanline - sprY
                if row >= 0 && row < height then Some(i, row) else None)
        let overflow = inRange.Length > 8
        let slots =
            inRange
            |> List.truncate 8
            |> List.map (fun (i, row) ->
                let tile = oam.[i * 4 + OamTile]
                let attrs = oam.[i * 4 + OamAttr]
                let x = int oam.[i * 4 + OamX]
                let tileRow = if attrs &&& AttrFlipV <> 0uy then height - 1 - row else row
                let lo = PpuMemory.read state cart (spritePatternAddr ctrl tile tileRow 0)
                let hi = PpuMemory.read state cart (spritePatternAddr ctrl tile tileRow 1)
                let lo' = if attrs &&& AttrFlipH <> 0uy then reverseBits lo else lo
                let hi' = if attrs &&& AttrFlipH <> 0uy then reverseBits hi else hi
                { X = x; Lo = lo'; Hi = hi'; Palette = attrs &&& AttrPalette; BehindBg = attrs &&& AttrPriority <> 0uy; OamIdx = i })
            |> Array.ofList
        let state' = if overflow then { state with Status = state.Status ||| PpuState.SpriteOverflow } else state
        (state', slots)

    let renderSprites (state: PpuState) (cart: Cartridge) (scanline: int) (slots: SpriteSlot[]) : PpuState =
        if state.Mask &&& PpuState.MaskSprEnable = 0uy || slots.Length = 0 then state
        else
            let baseIdx = scanline * 256
            let mutable sprite0Hit = false
            for slotIdx = slots.Length - 1 downto 0 do
                let slot = slots.[slotIdx]
                for bit = 0 to 7 do
                    let px = slot.X + bit
                    if px < 256 then
                        let shift = 7 - bit
                        let colorBit = ((int slot.Lo >>> shift) &&& 1) ||| (((int slot.Hi >>> shift) &&& 1) <<< 1)
                        if colorBit <> 0 then
                            let bgOpaque = state.BgLine.[px] <> 0uy
                            if slot.OamIdx = 0 && bgOpaque && px <> 255 then
                                // 左端 8px は左端クリップ（$2001 の BG bit1 または スプライト bit2 が
                                // 無効）なら sprite 0 hit しない（nesdev 仕様・blargg 05.left_clip）。
                                // お手本 Core は当時この抑止を持たず 05.left_clip を通していた。
                                // Core 側にも 2026-07-10 に同じ抑止が入っている（27b8dbfd）。
                                let leftClipActive =
                                    px < 8
                                    && (state.Mask &&& PpuState.MaskBgLeftClip = 0uy
                                        || state.Mask &&& PpuState.MaskSprLeftClip = 0uy)
                                if state.Mask &&& PpuState.MaskBgEnable <> 0uy && not leftClipActive then
                                    sprite0Hit <- true
                            let shouldDraw = not slot.BehindBg || not bgOpaque
                            let notMasked = px >= 8 || state.Mask &&& PpuState.MaskSprLeftClip <> 0uy
                            if shouldDraw && notMasked then
                                let palAddr = 0x3F10us + uint16 (int slot.Palette * 4 + colorBit)
                                let color = Palette.nesColors.[int (PpuMemory.read state cart palAddr) &&& 0x3F]
                                state.FrameBuffer.[baseIdx + px] <- color
            if sprite0Hit then { state with Status = state.Status ||| PpuState.SpriteZeroHit } else state
