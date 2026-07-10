// MiniNes の APU 単体を回して WAV に書き出す（savePng の音版）。
// 使い方: dotnet build tutorial/src/MiniNes && dotnet fsi tutorial/render-wav.fsx <出力.wav>
#r "src/MiniNes/bin/Debug/net10.0/MiniNes.dll"

open System.IO
open MiniNes.Apu

let outPath =
    match fsi.CommandLineArgs with
    | [| _; p |] -> p
    | _ -> "pulse-a440.wav"

// Pulse1（440Hz ラ）＋ Triangle（220Hz ＝ 1 オクターブ下のラ）＋ Noise（パーカッション）で 2 秒鳴らす
let mutable apu = Apu.initial ()
apu <- Apu.writeRegister apu 0x4015us 0x0Duy // Pulse1+Triangle+Noise enable（bit0|bit2|bit3）
// Pulse1: 440Hz（ラの音）・音量 15
apu <- Apu.writeRegister apu 0x4000us 0xBFuy // duty=50%・halt・constant vol=15
apu <- Apu.writeRegister apu 0x4002us 0xFDuy // timer low（253 → 1789773/(16×254) ≈ 440.4Hz）
apu <- Apu.writeRegister apu 0x4003us 0x00uy // timer high=0＋length ロード
// Triangle: 1 オクターブ下のラ（220Hz）。t = 1789773/(32×220)−1 ≈ 253
apu <- Apu.writeRegister apu 0x4008us 0xFFuy // halt・線形カウンタ 127
apu <- Apu.writeRegister apu 0x400Aus 0xFDuy // timer low（253）
apu <- Apu.writeRegister apu 0x400Bus 0x00uy // timer high＋length ロード
// Noise: パーカッション風（短周期・音量 8）
apu <- Apu.writeRegister apu 0x400Cus 0x38uy // halt・constant vol=8
apu <- Apu.writeRegister apu 0x400Eus 0x04uy // 周期 index 4
apu <- Apu.writeRegister apu 0x400Fus 0x08uy // length ロード

let samples = ResizeArray<int16>()

for _ in 1..120 do // 2 秒 ≈ 120 フレーム
    apu <- Apu.tickCycles apu 29780
    let apu', s = Apu.drainPcm apu
    apu <- apu'
    samples.AddRange s

// WAV（RIFF・PCM 16bit モノラル 44.1kHz）を手書きする＝44 バイトヘッダ＋データ。
// 関数に閉じ込めて use のスコープを明示する（トップレベル use の警告 FS0524 を避ける）。
let writeWav (path: string) =
    let dataLen = samples.Count * 2
    use w = new BinaryWriter(File.Create path)
    w.Write "RIFF"B
    w.Write(36 + dataLen)
    w.Write "WAVE"B
    w.Write "fmt "B
    w.Write 16
    w.Write 1us // PCM
    w.Write 1us // モノラル
    w.Write 44100
    w.Write(44100 * 2) // byteRate
    w.Write 2us // blockAlign
    w.Write 16us // bits
    w.Write "data"B
    w.Write dataLen

    for s in samples do
        w.Write s

writeWav outPath
printfn "%s に %d サンプル（%.1f 秒）を書き出した" outPath samples.Count (float samples.Count / 44100.0)
