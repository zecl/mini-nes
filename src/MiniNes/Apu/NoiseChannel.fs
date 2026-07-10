namespace MiniNes.Apu

/// Noise（疑似乱数ノイズ）チャンネル。15bit LFSR でノイズを生成する。
/// 音量はエンベロープ / 定音量（Pulse と同構造）、持続は長さカウンタで管理する。
/// 出典: https://www.nesdev.org/wiki/APU_Noise
module NoiseChannel =

    /// タイマ周期テーブル（NTSC、16 エントリ）。$400E bit3-0 がインデックス。
    let periodTable =
        [| 4; 8; 16; 32; 64; 96; 128; 160; 202; 254; 380; 508; 762; 1016; 2034; 4068 |]

    type State =
        { LengthHalt: bool // = エンベロープループ
          ConstantVolume: bool
          Volume: int
          Mode1: bool // $400E bit7（true = bit0^bit6 フィードバック）
          TimerPeriod: int
          TimerValue: int
          Shift: int // 15bit LFSR（初期値 1）
          LengthCounter: int
          EnvelopeStart: bool
          EnvelopeDivider: int
          EnvelopeDecay: int
          Enabled: bool }

    let initial: State =
        { LengthHalt = false
          ConstantVolume = false
          Volume = 0
          Mode1 = false
          TimerPeriod = periodTable.[0]
          TimerValue = 0
          Shift = 1
          LengthCounter = 0
          EnvelopeStart = false
          EnvelopeDivider = 0
          EnvelopeDecay = 0
          Enabled = false }

    /// $400C-$400F（offset 0-3）への書き込み。offset 1（$400D）は未使用。
    let write (s: State) (offset: int) (value: byte) : State =
        match offset with
        | 0 ->
            { s with
                LengthHalt = value &&& 0x20uy <> 0uy
                ConstantVolume = value &&& 0x10uy <> 0uy
                Volume = int (value &&& 0x0Fuy) }
        | 2 ->
            { s with
                Mode1 = value &&& 0x80uy <> 0uy
                TimerPeriod = periodTable.[int (value &&& 0x0Fuy)] }
        | 3 ->
            let length =
                if s.Enabled then
                    int (LengthCounter.lookup (int (value >>> 3)))
                else
                    s.LengthCounter

            { s with
                LengthCounter = length
                EnvelopeStart = true }
        | _ -> s

    let setEnabled (s: State) (enabled: bool) : State =
        if enabled then
            { s with Enabled = true }
        else
            { s with
                Enabled = false
                LengthCounter = 0 }

    /// タイマ（APU サイクル = 2 CPU サイクルごと）。0 通過で LFSR を 1 シフトする。
    let clockTimer (s: State) : State =
        if s.TimerValue = 0 then
            let tap =
                if s.Mode1 then
                    (s.Shift >>> 6) &&& 1
                else
                    (s.Shift >>> 1) &&& 1

            let feedback = (s.Shift &&& 1) ^^^ tap
            let shift' = (s.Shift >>> 1) ||| (feedback <<< 14)

            { s with
                TimerValue = s.TimerPeriod
                Shift = shift' }
        else
            { s with TimerValue = s.TimerValue - 1 }

    /// エンベロープ（フレームカウンタ quarter）。Pulse と同一ロジック。
    let clockEnvelope (s: State) : State =
        if s.EnvelopeStart then
            { s with
                EnvelopeStart = false
                EnvelopeDecay = 15
                EnvelopeDivider = s.Volume }
        elif s.EnvelopeDivider = 0 then
            let decay =
                if s.EnvelopeDecay = 0 then
                    (if s.LengthHalt then 15 else 0)
                else
                    s.EnvelopeDecay - 1

            { s with
                EnvelopeDivider = s.Volume
                EnvelopeDecay = decay }
        else
            { s with
                EnvelopeDivider = s.EnvelopeDivider - 1 }

    /// 長さカウンタ（フレームカウンタ half）。
    let clockLength (s: State) : State =
        if s.LengthCounter > 0 && not s.LengthHalt then
            { s with
                LengthCounter = s.LengthCounter - 1 }
        else
            s

    /// チャンネル出力（0〜15）。LFSR bit0=1 または長さ 0 / 無効でミュート。
    let output (s: State) : int =
        if not s.Enabled || s.LengthCounter = 0 || (s.Shift &&& 1) = 1 then
            0
        elif s.ConstantVolume then
            s.Volume
        else
            s.EnvelopeDecay
