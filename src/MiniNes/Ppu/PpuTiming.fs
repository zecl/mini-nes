namespace MiniNes.Ppu

// PPU タイミング。341 サイクル × 262 スキャンライン。vblank フラグの set/clear・
// odd-frame skip・pre-render の垂直コピー。戻り値の bool = NMI エッジ（vblank 突入時に 1 回）。
module PpuTiming =
    [<Literal>]
    let CyclesPerLine = 341

    let PreRenderLine = PpuState.PreRenderScanline
    let VBlankStartLine = PpuState.VBlankScanline

    let private isRenderingEnabled (state: PpuState) =
        state.Mask &&& PpuState.MaskBgEnable <> 0uy || state.Mask &&& PpuState.MaskSprEnable <> 0uy

    // pre-render の cycle 280-304 で v の垂直成分を t からコピー（描画有効時のみ）。
    let applyPreRender (state: PpuState) (cycle: int) : PpuState =
        if cycle >= 280 && cycle <= 304 && isRenderingEnabled state then
            { state with V = PpuBackground.copyVertical state.V state.T }
        else
            state

    // odd フレームかつ描画有効なら pre-render 末尾で 1 サイクルスキップ。
    let private oddFrameSkip (state: PpuState) (cycle': int) =
        state.Scanline = PreRenderLine
        && cycle' = CyclesPerLine - 1
        && (state.FrameCount &&& 1UL) = 1UL
        && (state.Mask &&& PpuState.MaskBgEnable) <> 0uy

    // スキャンライン境界処理。戻り値の bool = NMI エッジ。
    let private wrapScanline (state: PpuState) : struct (PpuState * bool) =
        let sl = state.Scanline + 1
        match sl with
        | n when n > PreRenderLine ->
            struct ({ state with Cycle = 0; Scanline = 0; FrameCount = state.FrameCount + 1UL }, false)
        | n when n = VBlankStartLine ->
            // vblank 突入。PPUCTRL bit7 が立っていれば NMI エッジを 1 回返す。
            let nmi = state.Ctrl &&& PpuState.NmiEnable <> 0uy
            struct ({ state with Cycle = 0; Scanline = sl; Status = state.Status ||| PpuState.VBlankFlag }, nmi)
        | n when n = PreRenderLine ->
            // Fable JS: ~~~ を 0xFF で閉じる
            struct ({ state with
                        Cycle = 0; Scanline = sl
                        Status = state.Status &&& (~~~PpuState.SpriteZeroHit &&& 0xFFuy) &&& (~~~PpuState.SpriteOverflow &&& 0xFFuy) }, false)
        | n -> struct ({ state with Cycle = 0; Scanline = n }, false)

    let advanceClock (state: PpuState) : struct (PpuState * bool) =
        let cycle' = state.Cycle + 1
        if cycle' >= CyclesPerLine || oddFrameSkip state cycle' then
            wrapScanline state
        elif state.Scanline = PreRenderLine && cycle' = 1 then
            // pre-render cycle 1 で vblank フラグを落とす。
            struct ({ state with Cycle = cycle'; Status = state.Status &&& (~~~PpuState.VBlankFlag &&& 0xFFuy) }, false)
        else
            struct ({ state with Cycle = cycle' }, false)
