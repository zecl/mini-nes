module MiniNes.Tests.ApuFrameCounterTests

open Xunit
open FsUnit.Xunit
open MiniNes.Apu

/// n サイクル tick して quarter/half イベントの発火サイクル位置を集める
let private collectEvents (n: int) (fc0: FrameCounter.State) =
    let mutable fc = fc0
    let quarters = ResizeArray<int>()
    let halves = ResizeArray<int>()

    for i in 1..n do
        let struct (fc', ev) = FrameCounter.tick fc
        fc <- fc'
        if ev.Quarter then quarters.Add i
        if ev.Half then halves.Add i

    fc, quarters |> List.ofSeq, halves |> List.ofSeq

[<Fact>]
let ``4 ステップ: 1 周期で quarter×4・half×2 が発火する`` () =
    let _, quarters, halves = collectEvents FrameCounter.Period4 FrameCounter.initial
    quarters.Length |> should equal 4
    halves.Length |> should equal 2

[<Fact>]
let ``5 ステップ: 1 周期で quarter×4・half×2（step4 は空撃ち）`` () =
    // ★write 経由で 5step を立てると ResetDelay=3（$4017 書き込みの 3〜4 サイクル遅延）が入り、
    //   Period5 回の tick では最終イベント（Cycle=37281）に 3 サイクル届かず quarters=3/halves=1 で落ちる。
    //   Core の FrameCounterTests も同じ罠を避けて Mode5Step 直接構築している＝それに倣う。
    let fc = { FrameCounter.initial with Mode5Step = true }
    let _, quarters, halves = collectEvents FrameCounter.Period5 fc
    quarters.Length |> should equal 4
    halves.Length |> should equal 2

[<Fact>]
let ``4 ステップ: IRQ イベントが周期末に発火する`` () =
    let mutable fc = FrameCounter.initial
    let mutable irqFired = false

    for _ in 1 .. FrameCounter.Period4 do
        let struct (fc', ev) = FrameCounter.tick fc
        fc <- fc'
        if ev.Irq then irqFired <- true

    irqFired |> should equal true
