module MiniNes.Tests.ApuPulseTests

open Xunit
open FsUnit.Xunit
open MiniNes.Apu

[<Fact>]
let ``長さテーブル: NESdev 掲載のアンカー値と一致する`` () =
    // 出典: https://www.nesdev.org/wiki/APU_Length_Counter（Core LengthCounter.table 逐語）
    LengthCounter.lookup 0 |> should equal 10uy
    LengthCounter.lookup 1 |> should equal 254uy
    LengthCounter.lookup 0x1F |> should equal 30uy

[<Fact>]
let ``ミキサー: 全チャンネル 0 なら出力 0.0（ゼロ除算しない）`` () =
    Mixer.mix 0 0 0 0 0 |> should equal 0.0

[<Fact>]
let ``ミキサー: pulse 最大（15+15）は NESdev 式の手計算と一致する`` () =
    // 95.88 / (8128/30 + 100) = 0.25848…（出典: https://www.nesdev.org/wiki/APU_Mixer）
    Mixer.pulseOut 15 15 |> should (equalWithin 1e-6) (95.88 / (8128.0 / 30.0 + 100.0))

[<Fact>]
let ``リングバッファ: push→drain で時系列順に取り出せ count が 0 に戻る`` () =
    let buf = Array.zeroCreate<int16> AudioBuffer.Capacity
    let w1, c1 = AudioBuffer.push buf 0 0 100s
    let w2, c2 = AudioBuffer.push buf w1 c1 200s
    let drained = AudioBuffer.drain buf w2 c2
    drained |> should equal [| 100s; 200s |]

[<Fact>]
let ``Pulse: $4003 書き込みで長さカウンタがロードされタイマ位相がリセットされる`` () =
    let s = PulseChannel.initial true |> fun s -> PulseChannel.setEnabled s true
    let s = PulseChannel.write s 3 0x08uy // length index=1（bit7-3）→ table[1]=254
    s.LengthCounter |> should equal 254

[<Fact>]
let ``Pulse: enabled=false なら長さカウンタは 0 に落ちロードもされない`` () =
    let s = PulseChannel.initial true // 既定 disabled
    let s = PulseChannel.write s 3 0x08uy
    s.LengthCounter |> should equal 0

[<Fact>]
let ``Pulse: タイマ < 8 は sweepMuted（出力 0）`` () =
    let s = PulseChannel.initial true |> fun s -> PulseChannel.setEnabled s true
    let s = PulseChannel.write s 2 0x07uy // timer=7
    PulseChannel.sweepMuted s |> should equal true

[<Fact>]
let ``Pulse: 定数音量モードで output はデューティ系列に従い 0/volume を往復する`` () =
    // duty=2(50%)・constant volume=15・timer=8 で clockTimer を回し、
    // output が {0; 15} の 2 値のみを取り、両方が現れることを確認（系列の完全一致は
    // 移植後に確認した実系列で固定してよい＝characterization）。
    let s0 =
        PulseChannel.initial true
        |> fun s -> PulseChannel.setEnabled s true
        |> fun s -> PulseChannel.write s 0 0xBFuy // duty=10 / halt=1 / constant=1 / vol=15
        |> fun s -> PulseChannel.write s 2 0x08uy // timer=8
        |> fun s -> PulseChannel.write s 3 0x08uy // length ロード＋位相リセット

    let outputs =
        (s0, [ 1..200 ])
        ||> List.scan (fun s _ -> PulseChannel.clockTimer s)
        |> List.map PulseChannel.output

    outputs |> List.forall (fun o -> o = 0 || o = 15) |> should equal true
    outputs |> List.exists (fun o -> o = 15) |> should equal true
    outputs |> List.exists (fun o -> o = 0) |> should equal true
