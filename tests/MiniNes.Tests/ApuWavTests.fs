module MiniNes.Tests.ApuWavTests

open Xunit
open FsUnit.Xunit
open MiniNes.Apu

/// Pulse1 を 440Hz・音量 15 で鳴らす設定（render-wav.fsx と同一値＝記事と単一ソース）
let private setupA440 (apu: ApuState) : ApuState =
    apu
    |> fun a -> Apu.writeRegister a 0x4015us 0x01uy // Pulse1 enable
    |> fun a -> Apu.writeRegister a 0x4000us 0xBFuy // duty=50%・halt・constant vol=15
    |> fun a -> Apu.writeRegister a 0x4002us 0xFDuy // timer low（253 → 440.4Hz）
    |> fun a -> Apu.writeRegister a 0x4003us 0x00uy // timer high=0＋length ロード

/// n フレーム相当（29780 CPU サイクル/フレーム）回して drain を連結する
let private renderFrames (n: int) (apu0: ApuState) : int16[] =
    let acc = ResizeArray<int16>()
    let mutable apu = apu0

    for _ in 1..n do
        apu <- Apu.tickCycles apu 29780
        let apu', samples = Apu.drainPcm apu
        apu <- apu'
        acc.AddRange samples

    acc.ToArray()

[<Fact>]
let ``60 フレームのサンプル数が 44.1kHz 換算の期待レンジに収まる`` () =
    let samples = renderFrames 60 (setupA440 (Apu.initial ()))
    // 60×29780 サイクル × 44100/1789773 ≈ 44,026。厳密値は実装後に実測して固定する。
    samples.Length |> should be (greaterThan 43900)
    samples.Length |> should be (lessThan 44100)

[<Fact>]
let ``Pulse1 有効時の出力に非ゼロサンプルが存在する（無音 WAV を緑にしない）`` () =
    let samples = renderFrames 10 (setupA440 (Apu.initial ()))
    samples |> Array.exists (fun s -> s <> 0s) |> should equal true

[<Fact>]
let ``何も設定しなければ全サンプル 0（無音）`` () =
    let samples = renderFrames 10 (Apu.initial ())
    samples |> Array.forall (fun s -> s = 0s) |> should equal true

[<Fact>]
let ``同一設定・同一フレーム数の PCM はバイト決定論（2 回実行で一致）`` () =
    let a = renderFrames 30 (setupA440 (Apu.initial ()))
    let b = renderFrames 30 (setupA440 (Apu.initial ()))
    a |> should equal b
