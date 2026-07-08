module MiniNes.Tests.PpuTimingTests

open MiniNes.Ppu
open FsUnit.Xunit
open Xunit

// n ドット進めた PpuState を得る。
let private advance (ppu: PpuState) (n: int) : PpuState =
    let mutable s = ppu
    for _ in 1..n do
        let struct (s', _) = PpuTiming.advanceClock s
        s <- s'
    s

[<Fact>]
let ``vblankフラグはscanline241cycle1で立つ`` () =
    // 241 ライン × 341 + 1 ドット進めると scanline=241, cycle=1。
    let ppu = advance (Ppu.create ()) (241 * 341 + 1)
    ppu.Scanline |> should equal 241
    ppu.Status &&& PpuState.VBlankFlag |> should equal PpuState.VBlankFlag

[<Fact>]
let ``NMIエッジはNmiEnable時にvblank突入で1回だけ立つ`` () =
    let ppu = { Ppu.create () with Ctrl = PpuState.NmiEnable }
    // scanline 240 の末尾（cycle 340）まで進め、次の 1 ドットで 241 へ突入させる。
    let ppu = advance ppu (241 * 341 - 1) // ここで scanline=240 cycle340（wrap直前）
    let struct (_, nmi) = PpuTiming.advanceClock ppu
    nmi |> should equal true

[<Fact>]
let ``vblankフラグはpre-render(261)cycle1で落ちる`` () =
    let ppu = advance (Ppu.create ()) (261 * 341 + 1)
    ppu.Scanline |> should equal 261
    ppu.Status &&& PpuState.VBlankFlag |> should equal 0uy
