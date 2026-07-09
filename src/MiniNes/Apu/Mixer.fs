namespace MiniNes.Apu

/// APU 非線形ミキサー（NESdev APU_Mixer / blargg apu_ref.txt 式）。
/// 5 チャンネルの生出力を実機どおりの非線形式で合成し 0.0..1.0 付近の float を返す。
/// 線形合算は音色が壊れるため禁止。
/// 出典: https://www.nesdev.org/wiki/APU_Mixer
module Mixer =

    /// Pulse 群（p1 + p2、各 0..15）の出力。両方 0 ならゼロ除算を避けて 0.0。
    let pulseOut (p1: int) (p2: int) : float =
        if p1 <= 0 && p2 <= 0 then
            0.0
        else
            95.88 / (8128.0 / float (p1 + p2) + 100.0)

    /// Triangle(0..15) + Noise(0..15) + DMC(0..127) 群の出力。全 0 ならゼロ除算を避けて 0.0。
    let tndOut (t: int) (n: int) (d: int) : float =
        if t <= 0 && n <= 0 && d <= 0 then
            0.0
        else
            159.79
            / (1.0 / (float t / 8227.0 + float n / 12241.0 + float d / 22638.0) + 100.0)

    /// 5 チャンネルを合成した最終出力（0.0..1.0 付近）。
    /// Pulse 群は (p1 + p2) を 1 変数として 1 回 pulseOut すること（個別に出して足さない）。
    let mix (p1: int) (p2: int) (t: int) (n: int) (d: int) : float = pulseOut p1 p2 + tndOut t n d
