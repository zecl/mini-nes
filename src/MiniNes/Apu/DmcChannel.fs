namespace MiniNes.Apu

/// DMC（デルタ変調）チャンネル。ROM のサンプルデータを 1bit ずつ読み、出力レベルを
/// ±2 して再生する。サンプルバッファが空のとき CPU メモリからバイトを取得する
/// （DMA スティール = CPU を数サイクル停止）。
///
/// メモリ読み出しは Bus 側が行う（`needsByte` / `currentAddress` / `provideByte`）。
/// これは Apu モジュールが BusState に依存しないため（循環回避）。
/// 出典: https://www.nesdev.org/wiki/APU_DMC
///
/// ★模範解答 Core の DmcChannel をそのまま逐語移植（Core は既に int・統一 write・setEnabled で
/// 他チャンネルと同型のため、アダプタ変換は不要）。
module DmcChannel =

    /// レート（タイマ周期、NTSC、CPU サイクル）。$4010 bit3-0 がインデックス。
    let rateTable =
        [| 428; 380; 340; 320; 286; 254; 226; 214; 190; 160; 142; 128; 106; 84; 72; 54 |]

    type State =
        { IrqEnabled: bool // $4010 bit7
          Loop: bool // $4010 bit6
          RatePeriod: int // レートテーブル値
          RateValue: int // タイマカウンタ
          OutputLevel: int // 7bit DAC（0-127）
          // サンプルアドレス / 長さ（再生中の現在値）
          SampleAddress: int // 現在の読み出しアドレス
          BytesRemaining: int
          // $4012/$4013 から計算した再生開始アドレス / 長さ（ループ・再スタート用）
          StartAddress: int
          StartLength: int
          // 出力ユニット
          SampleBuffer: int // -1 = 空、0-255 = フェッチ済みバイト
          ShiftReg: int
          BitsRemaining: int
          Silence: bool
          // IRQ フラグ（$4015 read / write でクリア）
          Irq: bool
          Enabled: bool }

    let initial: State =
        { IrqEnabled = false
          Loop = false
          RatePeriod = rateTable.[0]
          RateValue = rateTable.[0]
          OutputLevel = 0
          SampleAddress = 0xC000
          BytesRemaining = 0
          StartAddress = 0xC000
          StartLength = 0
          SampleBuffer = -1
          ShiftReg = 0
          BitsRemaining = 0
          Silence = true
          Irq = false
          Enabled = false }

    /// $4010-$4013（offset 0-3）への書き込み。
    let write (s: State) (offset: int) (value: byte) : State =
        match offset with
        | 0 ->
            let irqEnabled = value &&& 0x80uy <> 0uy
            // IRQ 無効化は DMC IRQ フラグをクリアする
            { s with
                IrqEnabled = irqEnabled
                Loop = value &&& 0x40uy <> 0uy
                RatePeriod = rateTable.[int (value &&& 0x0Fuy)]
                Irq = if irqEnabled then s.Irq else false }
        | 1 ->
            // 直接ロード（7bit DAC）
            { s with
                OutputLevel = int (value &&& 0x7Fuy) }
        | 2 ->
            // サンプル開始アドレス = $C000 + value * $40
            { s with
                StartAddress = 0xC000 + (int value <<< 6) }
        | 3 ->
            // サンプル長 = value * $10 + 1
            { s with
                StartLength = (int value <<< 4) + 1 }
        | _ -> s

    /// $4015 bit4 によるチャンネル有効 / 無効。
    /// 有効化時、残バイトが 0 ならサンプルを再スタート。無効化で残バイト 0。
    let setEnabled (s: State) (enabled: bool) : State =
        if enabled then
            if s.BytesRemaining = 0 then
                { s with
                    Enabled = true
                    SampleAddress = s.StartAddress
                    BytesRemaining = s.StartLength }
            else
                { s with Enabled = true }
        else
            { s with
                Enabled = false
                BytesRemaining = 0 }

    /// メモリリーダがバイトを要求しているか（バッファ空かつ残バイトあり）。
    let needsByte (s: State) : bool =
        s.SampleBuffer < 0 && s.BytesRemaining > 0

    /// 次にフェッチすべき CPU アドレス。
    let currentAddress (s: State) : uint16 = uint16 s.SampleAddress

    /// フェッチしたバイトをバッファに供給する。アドレス前進・残バイト減算・
    /// 終端処理（ループ or IRQ）を行う。
    let provideByte (s: State) (b: byte) : State =
        let addr' =
            if s.SampleAddress = 0xFFFF then
                0x8000
            else
                s.SampleAddress + 1

        let bytes' = s.BytesRemaining - 1

        let s' =
            { s with
                SampleBuffer = int b
                SampleAddress = addr'
                BytesRemaining = bytes' }

        if bytes' = 0 then
            if s'.Loop then
                { s' with
                    SampleAddress = s'.StartAddress
                    BytesRemaining = s'.StartLength }
            elif s'.IrqEnabled then
                { s' with Irq = true }
            else
                s'
        else
            s'

    /// タイマ（CPU レートで毎サイクル）。出力ユニットを 1 ステップ進める。
    /// DMC のレート値は実周期そのもの（Pulse 等の t+1 とは異なる）ため、decrement-first で
    /// period = RatePeriod ちょうどにする（apu_test 8-dmc_rates 準拠）。
    let clockTimer (s: State) : State =
        let rv = s.RateValue - 1

        if rv > 0 then
            { s with RateValue = rv }
        else
            // 出力サイクル開始（bits=0 のとき新サイクル）
            let s =
                if s.BitsRemaining = 0 then
                    if s.SampleBuffer < 0 then
                        { s with
                            BitsRemaining = 8
                            Silence = true }
                    else
                        { s with
                            BitsRemaining = 8
                            Silence = false
                            ShiftReg = s.SampleBuffer
                            SampleBuffer = -1 }
                else
                    s

            // デルタ変調（非サイレンス時のみ ±2）
            let output =
                if s.Silence then
                    s.OutputLevel
                elif s.ShiftReg &&& 1 = 1 then
                    if s.OutputLevel <= 125 then
                        s.OutputLevel + 2
                    else
                        s.OutputLevel
                else if s.OutputLevel >= 2 then
                    s.OutputLevel - 2
                else
                    s.OutputLevel

            { s with
                RateValue = s.RatePeriod
                OutputLevel = output
                ShiftReg = s.ShiftReg >>> 1
                BitsRemaining = s.BitsRemaining - 1 }

    /// 出力レベル（0-127）。
    let output (s: State) : int = s.OutputLevel
