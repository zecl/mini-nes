namespace MiniNes.Apu

/// Triangle（三角波）チャンネル。音量制御はなく、32 ステップ固定テーブルで三角波を生成する。
/// 周波数はタイマ、持続は長さカウンタと線形カウンタ（より細かい制御）の 2 つのゲートで管理する。
///
/// Pulse と違いエンベロープ / スイープは無く、音量は固定（0〜15 の階段）。タイマは APU サイクル
/// でなく **CPU サイクルごと**に進む（Pulse の 2 倍の分解能）。
/// 出典: https://www.nesdev.org/wiki/APU_Triangle
///
/// ★模範解答 Core の TriangleChannel をそのまま逐語移植（Core は既に int・統一 write・setEnabled
/// で PulseChannel と同型のため、アダプタ変換は不要）。
module TriangleChannel =

    /// 32 ステップの三角波シーケンス（15→0, 0→15 の対称階段）。
    let private sequence =
        [| 15; 14; 13; 12; 11; 10; 9; 8; 7; 6; 5; 4; 3; 2; 1; 0
           0; 1; 2; 3; 4; 5; 6; 7; 8; 9; 10; 11; 12; 13; 14; 15 |]

    type State =
        { // $4008 bit7: 制御フラグ（= 長さカウンタ停止 / 線形カウンタ制御）
          LengthHalt: bool
          // $4008 bit6-0: 線形カウンタリロード値
          LinearReloadValue: int
          // 線形カウンタのリロードフラグ（$400B 書き込みでセット）
          LinearReload: bool
          LinearCounter: int
          // $400A/$400B タイマ（11bit）。CPU レートで駆動。
          TimerPeriod: int
          TimerValue: int
          SequenceStep: int // 0-31
          LengthCounter: int
          Enabled: bool }

    let initial: State =
        { LengthHalt = false
          LinearReloadValue = 0
          LinearReload = false
          LinearCounter = 0
          TimerPeriod = 0
          TimerValue = 0
          SequenceStep = 0
          LengthCounter = 0
          Enabled = false }

    /// $4008-$400B（offset 0-3）への書き込み。offset 1（$4009）は未使用。
    let write (s: State) (offset: int) (value: byte) : State =
        match offset with
        | 0 ->
            { s with
                LengthHalt = value &&& 0x80uy <> 0uy
                LinearReloadValue = int (value &&& 0x7Fuy) }
        | 2 ->
            { s with
                TimerPeriod = (s.TimerPeriod &&& 0x700) ||| int value }
        | 3 ->
            let timerPeriod = (s.TimerPeriod &&& 0x0FF) ||| ((int value &&& 0x7) <<< 8)

            let length =
                if s.Enabled then
                    int (LengthCounter.lookup (int (value >>> 3)))
                else
                    s.LengthCounter

            { s with
                TimerPeriod = timerPeriod
                LengthCounter = length
                LinearReload = true }
        | _ -> s

    /// $4015 によるチャンネル有効 / 無効。無効化で長さカウンタを 0 クリアする。
    let setEnabled (s: State) (enabled: bool) : State =
        if enabled then
            { s with Enabled = true }
        else
            { s with
                Enabled = false
                LengthCounter = 0 }

    /// タイマ（CPU レートで毎サイクル）。0 通過でシーケンサを進める。
    /// ただし長さカウンタと線形カウンタの両方が非ゼロのときだけステップが進む。
    let clockTimer (s: State) : State =
        if s.TimerValue = 0 then
            let advance = s.LengthCounter > 0 && s.LinearCounter > 0

            { s with
                TimerValue = s.TimerPeriod
                SequenceStep =
                    if advance then
                        (s.SequenceStep + 1) &&& 31
                    else
                        s.SequenceStep }
        else
            { s with TimerValue = s.TimerValue - 1 }

    /// 線形カウンタ（フレームカウンタ quarter）。
    let clockLinear (s: State) : State =
        let counter =
            if s.LinearReload then s.LinearReloadValue
            elif s.LinearCounter > 0 then s.LinearCounter - 1
            else 0

        // 制御フラグ（LengthHalt）がクリアならリロードフラグもクリア
        let reload = if s.LengthHalt then s.LinearReload else false

        { s with
            LinearCounter = counter
            LinearReload = reload }

    /// 長さカウンタ（フレームカウンタ half）。制御フラグ時は減らさない。
    let clockLength (s: State) : State =
        if s.LengthCounter > 0 && not s.LengthHalt then
            { s with
                LengthCounter = s.LengthCounter - 1 }
        else
            s

    /// チャンネル出力（0〜15）。タイマ周期 < 2 は超高周波のためミュート。
    let output (s: State) : int =
        if s.TimerPeriod < 2 then 0 else sequence.[s.SequenceStep]
