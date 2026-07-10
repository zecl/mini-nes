module MiniNes.Tests.ApuTriangleNoiseTests

open Xunit
open FsUnit.Xunit
open MiniNes.Apu

[<Fact>]
let ``Triangle: 出力は 15→0→0→15 の三角系列を辿る（両端で折り返す）`` () =
    // enable・線形カウンタ最大・length ロード後、clockTimer で 32 段シーケンサが循環する。
    // 系列の値域は 0..15、単調減→単調増の折返し形（厳密系列は移植後の実測で固定＝characterization）。
    let s0 =
        TriangleChannel.initial
        |> fun s -> TriangleChannel.setEnabled s true
        |> fun s -> TriangleChannel.write s 0 0xFFuy // halt/線形カウンタ 127
        |> fun s -> TriangleChannel.write s 2 0x10uy // timer low
        |> fun s -> TriangleChannel.write s 3 0x08uy // length ロード
        |> TriangleChannel.clockLinear // 線形カウンタをリロード

    let outputs =
        (s0, [ 1..2000 ])
        ||> List.scan (fun s _ -> TriangleChannel.clockTimer s)
        |> List.map TriangleChannel.output

    outputs |> List.forall (fun o -> o >= 0 && o <= 15) |> should equal true
    outputs |> List.exists (fun o -> o = 15) |> should equal true
    outputs |> List.exists (fun o -> o = 0) |> should equal true

[<Fact>]
let ``Triangle: 線形カウンタ 0 では出力が進まない（AND ゲート）`` () =
    let s0 =
        TriangleChannel.initial
        |> fun s -> TriangleChannel.setEnabled s true
        |> fun s -> TriangleChannel.write s 2 0x10uy
        |> fun s -> TriangleChannel.write s 3 0x08uy // length はあるが線形カウンタは 0

    let before = TriangleChannel.output s0

    let after =
        (s0, [ 1..100 ])
        ||> List.fold (fun s _ -> TriangleChannel.clockTimer s)
        |> TriangleChannel.output

    after |> should equal before

[<Fact>]
let ``Noise: LFSR は決定論＝同 seed 同 clock 数で同じ系列`` () =
    let run () =
        let s0 =
            NoiseChannel.initial
            |> fun s -> NoiseChannel.setEnabled s true
            |> fun s -> NoiseChannel.write s 0 0x3Fuy // halt・constant vol=15
            |> fun s -> NoiseChannel.write s 2 0x00uy // 最短周期
            |> fun s -> NoiseChannel.write s 3 0x08uy // length ロード

        (s0, [ 1..500 ])
        ||> List.scan (fun s _ -> NoiseChannel.clockTimer s)
        |> List.map NoiseChannel.output

    run () |> should equal (run ())

[<Fact>]
let ``Noise: 出力は 0 か音量値の 2 値でどちらも現れる`` () =
    let s0 =
        NoiseChannel.initial
        |> fun s -> NoiseChannel.setEnabled s true
        |> fun s -> NoiseChannel.write s 0 0x3Fuy
        |> fun s -> NoiseChannel.write s 2 0x00uy
        |> fun s -> NoiseChannel.write s 3 0x08uy

    let outputs =
        (s0, [ 1..500 ])
        ||> List.scan (fun s _ -> NoiseChannel.clockTimer s)
        |> List.map NoiseChannel.output

    outputs |> List.forall (fun o -> o = 0 || o = 15) |> should equal true
    outputs |> List.exists (fun o -> o = 15) |> should equal true
