namespace MiniNes.Apu

/// Pulse（矩形波）チャンネル。Pulse 1 / Pulse 2 は同一構造で、スイープのネゲート計算
/// （Pulse 1 はさらに 1 を引く）だけが異なる。
///
/// 構成: 11bit タイマ → 8 ステップデューティシーケンサ、音量エンベロープ、
/// 長さカウンタ、ピッチスイープ。出力は 0〜15。
/// 出典: https://www.nesdev.org/wiki/APU_Pulse
module PulseChannel =

    /// デューティシーケンス（8 ステップ）。output = dutyTable.[duty].[step]。
    let private dutyTable =
        [| [| 0uy; 1uy; 0uy; 0uy; 0uy; 0uy; 0uy; 0uy |] // 12.5%
           [| 0uy; 1uy; 1uy; 0uy; 0uy; 0uy; 0uy; 0uy |] // 25%
           [| 0uy; 1uy; 1uy; 1uy; 1uy; 0uy; 0uy; 0uy |] // 50%
           [| 1uy; 0uy; 0uy; 1uy; 1uy; 1uy; 1uy; 1uy |] |] // 25% 反転（75%）

    type State =
        { // $4000
          Duty: int // 0-3
          LengthHalt: bool // = エンベロープループ
          ConstantVolume: bool
          Volume: int // 0-15（定音量値 or エンベロープ周期）
          // $4001 スイープ
          SweepEnabled: bool
          SweepPeriod: int // 0-7
          SweepNegate: bool
          SweepShift: int // 0-7
          SweepReload: bool
          SweepDivider: int
          // $4002/$4003 タイマ
          TimerPeriod: int // 11bit
          TimerValue: int
          DutyStep: int // 0-7
          // 長さカウンタ
          LengthCounter: int
          // エンベロープ
          EnvelopeStart: bool
          EnvelopeDivider: int
          EnvelopeDecay: int // 15→0
          // $4015 チャンネル有効
          Enabled: bool
          // Pulse 1 か（スイープのネゲート計算差）
          IsPulse1: bool }

    let initial (isPulse1: bool) : State =
        { Duty = 0
          LengthHalt = false
          ConstantVolume = false
          Volume = 0
          SweepEnabled = false
          SweepPeriod = 0
          SweepNegate = false
          SweepShift = 0
          SweepReload = false
          SweepDivider = 0
          TimerPeriod = 0
          TimerValue = 0
          DutyStep = 0
          LengthCounter = 0
          EnvelopeStart = false
          EnvelopeDivider = 0
          EnvelopeDecay = 0
          Enabled = false
          IsPulse1 = isPulse1 }

    /// $4000-$4003（offset 0-3）への書き込み。
    let write (s: State) (offset: int) (value: byte) : State =
        match offset with
        | 0 ->
            { s with
                Duty = int (value >>> 6) &&& 0x3
                LengthHalt = value &&& 0x20uy <> 0uy
                ConstantVolume = value &&& 0x10uy <> 0uy
                Volume = int (value &&& 0x0Fuy) }
        | 1 ->
            { s with
                SweepEnabled = value &&& 0x80uy <> 0uy
                SweepPeriod = int (value >>> 4) &&& 0x7
                SweepNegate = value &&& 0x08uy <> 0uy
                SweepShift = int (value &&& 0x07uy)
                SweepReload = true }
        | 2 ->
            { s with
                TimerPeriod = (s.TimerPeriod &&& 0x700) ||| int value }
        | 3 ->
            // タイマ上位 3bit、長さカウンタロード（有効時）、エンベロープ / デューティ位相リスタート
            let timerPeriod = (s.TimerPeriod &&& 0x0FF) ||| ((int value &&& 0x7) <<< 8)

            let length =
                if s.Enabled then
                    int (LengthCounter.lookup (int (value >>> 3)))
                else
                    s.LengthCounter

            { s with
                TimerPeriod = timerPeriod
                LengthCounter = length
                DutyStep = 0
                EnvelopeStart = true }
        | _ -> s

    /// $4015 によるチャンネル有効 / 無効。無効化で長さカウンタを 0 クリアする。
    let setEnabled (s: State) (enabled: bool) : State =
        if enabled then
            { s with Enabled = true }
        else
            { s with
                Enabled = false
                LengthCounter = 0 }

    /// タイマ（APU サイクル = 2 CPU サイクルごと）。0 でデューティを 1 ステップ進める。
    let clockTimer (s: State) : State =
        if s.TimerValue = 0 then
            { s with
                TimerValue = s.TimerPeriod
                DutyStep = (s.DutyStep + 1) &&& 7 }
        else
            { s with TimerValue = s.TimerValue - 1 }

    /// エンベロープ（フレームカウンタ quarter）。
    let clockEnvelope (s: State) : State =
        if s.EnvelopeStart then
            { s with
                EnvelopeStart = false
                EnvelopeDecay = 15
                EnvelopeDivider = s.Volume }
        elif s.EnvelopeDivider = 0 then
            let decay =
                if s.EnvelopeDecay = 0 then
                    (if s.LengthHalt then 15 else 0) // ループ時のみ 15 へ巻き戻す
                else
                    s.EnvelopeDecay - 1

            { s with
                EnvelopeDivider = s.Volume
                EnvelopeDecay = decay }
        else
            { s with
                EnvelopeDivider = s.EnvelopeDivider - 1 }

    /// スイープ後のターゲット周期。Pulse 1 は 1 の補数（-c-1）、Pulse 2 は 2 の補数（-c）。
    /// Music View がミュート判定（target > $7FF）に再利用するため public（単一ソース・挙動不変）。
    let sweepTarget (s: State) : int =
        let change = s.TimerPeriod >>> s.SweepShift

        if s.SweepNegate then
            if s.IsPulse1 then
                s.TimerPeriod - change - 1
            else
                s.TimerPeriod - change
        else
            s.TimerPeriod + change

    /// スイープ / 周期によるミュート条件（タイマ周期 < 8 またはターゲット > $7FF）。
    /// 解析パネルが参照する単一ソースゆえ public（挙動は無改変）。
    let sweepMuted (s: State) : bool =
        s.TimerPeriod < 8 || sweepTarget s > 0x7FF

    /// 長さカウンタ（フレームカウンタ half）。停止フラグ時は減らさない。
    let clockLength (s: State) : State =
        if s.LengthCounter > 0 && not s.LengthHalt then
            { s with
                LengthCounter = s.LengthCounter - 1 }
        else
            s

    /// スイープ（フレームカウンタ half）。
    let clockSweep (s: State) : State =
        let apply =
            s.SweepDivider = 0 && s.SweepEnabled && s.SweepShift > 0 && not (sweepMuted s)

        let period' = if apply then sweepTarget s else s.TimerPeriod

        let divider', reload' =
            if s.SweepDivider = 0 || s.SweepReload then
                s.SweepPeriod, false
            else
                s.SweepDivider - 1, s.SweepReload

        { s with
            TimerPeriod = period'
            SweepDivider = divider'
            SweepReload = reload' }

    /// チャンネル出力（0〜15）。ミュート条件は無効 / 長さ 0 / スイープミュート / デューティ 0。
    let output (s: State) : int =
        if
            not s.Enabled
            || s.LengthCounter = 0
            || sweepMuted s
            || dutyTable.[s.Duty].[s.DutyStep] = 0uy
        then
            0
        elif s.ConstantVolume then
            s.Volume
        else
            s.EnvelopeDecay
