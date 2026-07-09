namespace MiniNes.Apu

/// APU フレームカウンタ（フレームシーケンサ）。$4017 で制御する。
/// CPU クロックで駆動し、4 / 5 ステップ周期で各チャンネルのエンベロープ・
/// 長さカウンタ・スイープ等を定期的に刻む。さらに 4 ステップモードでは
/// フレーム IRQ を発火する。
/// 出典: https://www.nesdev.org/wiki/APU_Frame_Counter
module FrameCounter =

    /// 1 ティックで発生するクロックイベント。
    /// Quarter = エンベロープ + 三角波線形カウンタ、Half = 長さカウンタ + スイープ。
    /// Irq = この境界でフレーム IRQ フラグを立てるべきか（4 ステップ・抑制なし時のみ）。
    type ClockEvent =
        { Quarter: bool; Half: bool; Irq: bool }

    let noEvent =
        { Quarter = false
          Half = false
          Irq = false }

    type State =
        { // $4017 bit7。true = 5 ステップモード（IRQ なし）
          Mode5Step: bool
          // $4017 bit6。true = フレーム IRQ 抑制
          IrqInhibit: bool
          // $4017 書き込み（リセット）からの CPU サイクル数
          Cycle: int
          // $4017 書き込み後のリセット遅延（残り CPU サイクル）。0 = 遅延なし。
          // 実機は書き込みから 3〜4 CPU サイクル後にカウンタが 0 にリセットされる
          // （even/odd 分周位相で 3 or 4）。これが無いと全イベントが「too soon」になる。
          ResetDelay: int }

    let initial =
        { Mode5Step = false
          IrqInhibit = false
          Cycle = 0
          ResetDelay = 0 }

    // NTSC のステップ境界（CPU サイクル）。
    // APU は 2 CPU サイクルごとに駆動するため、NESdev の APU クロック値
    // （3728.5 / 7456.5 / …）を 2 倍した整数として CPU サイクルで扱う。
    //
    // 4 ステップ: 7457(Q) 14913(Q+H) 22371(Q) 29829(Q+H+IRQ) → 29830 で 0 に戻る
    // 5 ステップ: 7457(Q) 14913(Q+H) 22371(Q) 29829(なし)   37281(Q+H) → 37282 で 0 に戻る

    /// 1 周期の CPU サイクル数（4step=29830 / 5step=37282）。tick の reset literal と一致
    /// （ドリフトは「tick を period 回すと Cycle が 0 に戻る」テストで担保）。
    [<Literal>]
    let Period4 = 29830

    [<Literal>]
    let Period5 = 37282

    // ステップ開始境界（CPU サイクル・step0 は cycle 0 開始ゆえ除く）。currentStep の純粋導出に使う。
    let private stepStarts4 = [| 7457; 14913; 22371 |]
    let private stepStarts5 = [| 7457; 14913; 22371; 29829 |]

    /// フレーム 1 周期の CPU サイクル数（read-only 派生・表示用）。
    let period (mode5Step: bool) : int = if mode5Step then Period5 else Period4

    /// ステップ数（4step=4 / 5step=5）。
    let stepCount (mode5Step: bool) : int = if mode5Step then 5 else 4

    /// 現在のステップ index（0..stepCount-1）。Cycle と Mode から純粋導出（境界以下の数を数える）。
    let currentStep (s: State) : int =
        let starts = if s.Mode5Step then stepStarts5 else stepStarts4
        starts |> Array.filter (fun b -> b <= s.Cycle) |> Array.length

    /// $4017 書き込み: モード / 抑制フラグをラッチし、リセットを 3〜4 サイクル後に予約する。
    /// evenCycle: 書き込み時の APU 分周位相（リセット遅延が 3 or 4 に変わる）。
    let write (state: State) (value: byte) (evenCycle: bool) : State =
        // even/odd 位相でリセット遅延が 3 or 4 CPU サイクル（実測で確定）。
        let delay = if evenCycle then 4 else 3

        { state with
            Mode5Step = value &&& 0x80uy <> 0uy
            IrqInhibit = value &&& 0x40uy <> 0uy
            ResetDelay = delay }

    /// 1 CPU サイクル進める。境界に達したらクロックイベントを返す。
    /// 戻り値は struct タプル（毎 CPU サイクルのホットパス。ヒープ Tuple alloc を避ける）。
    let tick (state: State) : struct (State * ClockEvent) =
        // リセット遅延中: カウンタは進めず、遅延が切れた瞬間に Cycle=0 へ。
        if state.ResetDelay > 0 then
            let d = state.ResetDelay - 1

            if d = 0 then
                struct ({ state with ResetDelay = 0; Cycle = 0 }, noEvent)
            else
                struct ({ state with ResetDelay = d }, noEvent)
        else

            let c = state.Cycle + 1

            if not state.Mode5Step then
                match c with
                | 7457 ->
                    struct ({ state with Cycle = c },
                            { Quarter = true
                              Half = false
                              Irq = false })
                | 14913 ->
                    struct ({ state with Cycle = c },
                            { Quarter = true
                              Half = true
                              Irq = false })
                | 22371 ->
                    struct ({ state with Cycle = c },
                            { Quarter = true
                              Half = false
                              Irq = false })
                // フレーム IRQ フラグは 29828 / 29829 / 29830 の 3 CPU サイクルで連続アサートされる
                // （6-irq_flag_timing が要求）。長さ・エンベロープクロックは 29829。
                | 29828 ->
                    struct ({ state with Cycle = c },
                            { Quarter = false
                              Half = false
                              Irq = true })
                | 29829 ->
                    struct ({ state with Cycle = c },
                            { Quarter = true
                              Half = true
                              Irq = true })
                | 29830 ->
                    struct ({ state with Cycle = 0 },
                            { Quarter = false
                              Half = false
                              Irq = true })
                | _ -> struct ({ state with Cycle = c }, noEvent)
            else
                match c with
                | 7457 ->
                    struct ({ state with Cycle = c },
                            { Quarter = true
                              Half = false
                              Irq = false })
                | 14913 ->
                    struct ({ state with Cycle = c },
                            { Quarter = true
                              Half = true
                              Irq = false })
                | 22371 ->
                    struct ({ state with Cycle = c },
                            { Quarter = true
                              Half = false
                              Irq = false })
                | 37281 ->
                    struct ({ state with Cycle = c },
                            { Quarter = true
                              Half = true
                              Irq = false })
                | 37282 -> struct ({ state with Cycle = 0 }, noEvent)
                | _ -> struct ({ state with Cycle = c }, noEvent)
