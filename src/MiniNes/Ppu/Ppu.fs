namespace MiniNes.Ppu

open MiniNes.Cartridge

// PPU オーケストレータ。step は CPU 1 サイクルにつき 3 回呼ばれるホットパス。
// 可視ラインの cycle 256 で renderScanline、pre-render では垂直コピーのみ処理する。
module Ppu =
    let create () : PpuState = PpuState.create ()
    let initial : PpuState = create ()

    // 描画イベント。可視ライン（0-239）の cycle 256 で 1 ライン描画。
    let private processDotEvents (state: PpuState) (cart: Cartridge) : PpuState =
        match state.Scanline, state.Cycle with
        | sl, 256 when sl < PpuState.VBlankScanline - 1 -> PpuBackground.renderScanline state cart
        | sl, _ when sl = PpuTiming.PreRenderLine -> PpuTiming.applyPreRender state state.Cycle
        | _ -> state

    // 1 ドット進める。戻り値の bool = NMI エッジ。
    let step (state: PpuState) (cart: Cartridge) : struct (PpuState * bool) =
        let struct (state', nmi) = PpuTiming.advanceClock state
        struct (processDotEvents state' cart, nmi)

    // n ドット tick（テスト/駆動用）。
    let tick (state: PpuState) (cart: Cartridge) (ppuCycles: int) : PpuState * bool =
        let rec loop s anyNmi remaining =
            if remaining <= 0 then (s, anyNmi)
            else
                let struct (s', nmi) = step s cart
                loop s' (anyNmi || nmi) (remaining - 1)
        loop state false ppuCycles
