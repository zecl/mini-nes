namespace MiniNes.Apu

/// APU（CPU 内蔵音源）の状態。CpuState / PpuState と同じく不変 record で表し、
/// 操作は module Apu の関数が次状態を返す。
///
/// ch6-1 段階ではフレームカウンタと Pulse×2・PCM 生成のみを保持する。
/// Triangle / Noise は ch6-2、DMC は ch6-3 で追加する。
[<NoComparison; NoEquality>]
type ApuState =
    { // フレームシーケンサ（$4017 制御）
      FrameCounter: FrameCounter.State
      // Pulse（矩形波）2 チャンネル。各々が長さカウンタ・エンベロープ・スイープを持つ。
      Pulse1: PulseChannel.State
      Pulse2: PulseChannel.State
      // APU サイクル（2 CPU サイクル）位相。Pulse タイマは APU サイクルごとに刻む。
      EvenCycle: bool
      // フレーム IRQ フラグ。4 ステップモードかつ $4017 bit6=0 のとき step4 で立ち、
      // $4015 読み取りでクリアされる。
      FrameIrq: bool
      // --- サンプル生成（44.1kHz ダウンサンプル + PCM リングバッファ）---
      // CPU クロック累積。毎サイクル +1789773 し、44100 を超えるごとに 1 サンプル emit。
      SampleAcc: int64
      // PCM リングバッファ（int16）。AudioBuffer が in-place 更新し Write/Count を差し替える。
      PcmBuffer: int16[]
      PcmWrite: int
      PcmCount: int }
