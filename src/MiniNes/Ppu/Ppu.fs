namespace MiniNes.Ppu

open MiniNes.Cartridge

// PPU オーケストレータ。step は CPU 1 サイクルにつき 3 回呼ばれるホットパス。
// Task 1 では per-scanline 描画は未実装（ch3-4）。pre-render の垂直コピーのみ処理する。
module Ppu =
    let create () : PpuState = PpuState.create ()
    let initial : PpuState = create ()

    // 描画イベント（Task 1 は pre-render の applyPreRender のみ。可視ラインの描画は ch3-4）。
    let private processDotEvents (state: PpuState) (_cart: Cartridge) : PpuState =
        if state.Scanline = PpuTiming.PreRenderLine then PpuTiming.applyPreRender state state.Cycle
        else state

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
