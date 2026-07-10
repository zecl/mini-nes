namespace MiniNes.Apu

/// APU オーケストレーター。Bus からレジスタ読み書きを受け取り、CPU サイクルごとに
/// tick してフレームカウンタ・各チャンネルを進める。
///
/// ch6-1 段階: フレームカウンタ + Pulse×2 + $4015 / $4017 + IRQ + PCM 生成。
/// Triangle / Noise は ch6-2、DMC は ch6-3 で追加する。
module Apu =

    // ★Bus.initial と同じく関数（unit -> ApuState）にする。値（let initial: ApuState）だと
    // PcmBuffer 配列が全参照で共有され、複数のエミュインスタンスが同じ音声メモリを踏み合う。
    // Ram / VRAM / PrgRam と同じく「大きなメモリ＝インスタンス独立の可変配列」を守るため、
    // 呼ぶたびに新しい PcmBuffer を確保する（不変設計の一貫）。
    let initial () : ApuState =
        { FrameCounter = FrameCounter.initial
          Pulse1 = PulseChannel.initial true
          Pulse2 = PulseChannel.initial false
          Triangle = TriangleChannel.initial
          Noise = NoiseChannel.initial
          Dmc = DmcChannel.initial
          EvenCycle = false
          FrameIrq = false
          SampleAcc = 0L
          PcmBuffer = Array.zeroCreate<int16> AudioBuffer.Capacity
          PcmWrite = 0
          PcmCount = 0 }

    // 全チャンネルへ quarter（エンベロープ + 三角線形カウンタ）クロックを配る
    let private clockQuarter (state: ApuState) : ApuState =
        { state with
            Pulse1 = PulseChannel.clockEnvelope state.Pulse1
            Pulse2 = PulseChannel.clockEnvelope state.Pulse2
            Triangle = TriangleChannel.clockLinear state.Triangle
            Noise = NoiseChannel.clockEnvelope state.Noise }

    // 全チャンネルへ half（長さカウンタ + Pulse スイープ）クロックを配る
    let private clockHalf (state: ApuState) : ApuState =
        { state with
            Pulse1 = state.Pulse1 |> PulseChannel.clockLength |> PulseChannel.clockSweep
            Pulse2 = state.Pulse2 |> PulseChannel.clockLength |> PulseChannel.clockSweep
            Triangle = TriangleChannel.clockLength state.Triangle
            Noise = NoiseChannel.clockLength state.Noise }

    /// $4000-$4017 のレジスタ書き込み。
    let writeRegister (state: ApuState) (addr: uint16) (value: byte) : ApuState =
        match addr with
        | a when a >= 0x4000us && a <= 0x4003us ->
            { state with
                Pulse1 = PulseChannel.write state.Pulse1 (int (a - 0x4000us)) value }
        | a when a >= 0x4004us && a <= 0x4007us ->
            { state with
                Pulse2 = PulseChannel.write state.Pulse2 (int (a - 0x4004us)) value }
        | a when a >= 0x4008us && a <= 0x400Bus ->
            { state with
                Triangle = TriangleChannel.write state.Triangle (int (a - 0x4008us)) value }
        | a when a >= 0x400Cus && a <= 0x400Fus ->
            { state with
                Noise = NoiseChannel.write state.Noise (int (a - 0x400Cus)) value }
        | a when a >= 0x4010us && a <= 0x4013us ->
            { state with
                Dmc = DmcChannel.write state.Dmc (int (a - 0x4010us)) value }
        | 0x4015us ->
            // チャンネル enable（bit0=Pulse1 / bit1=Pulse2 / bit2=Triangle / bit3=Noise / bit4=DMC）。
            // $4015 書き込みは DMC IRQ をクリアする。
            { state with
                Pulse1 = PulseChannel.setEnabled state.Pulse1 (value &&& 0x01uy <> 0uy)
                Pulse2 = PulseChannel.setEnabled state.Pulse2 (value &&& 0x02uy <> 0uy)
                Triangle = TriangleChannel.setEnabled state.Triangle (value &&& 0x04uy <> 0uy)
                Noise = NoiseChannel.setEnabled state.Noise (value &&& 0x08uy <> 0uy)
                Dmc =
                    { DmcChannel.setEnabled state.Dmc (value &&& 0x10uy <> 0uy) with
                        Irq = false } }
        | 0x4017us ->
            // フレームカウンタ制御。bit6=1（IRQ 抑制）ならフレーム IRQ も即クリア。
            // bit7=1（5 ステップ）書き込みは即 quarter+half クロック。
            let fc = FrameCounter.write state.FrameCounter value state.EvenCycle
            let frameIrq = if fc.IrqInhibit then false else state.FrameIrq

            let state' =
                { state with
                    FrameCounter = fc
                    FrameIrq = frameIrq }

            if fc.Mode5Step then
                state' |> clockQuarter |> clockHalf
            else
                state'
        | _ ->
            // 上記以外（未使用アドレス）は無視。
            state

    /// $4015 ステータス読み取り。
    /// bit0=Pulse1 長さ>0, bit1=Pulse2 長さ>0, bit2=Triangle 長さ>0, bit3=Noise 長さ>0,
    /// bit4=DMC 残バイト>0, bit6=フレーム IRQ, bit7=DMC IRQ。
    /// 読み取り副作用: フレーム IRQ フラグをクリア（DMC IRQ は維持）。
    let readStatus (state: ApuState) : ApuState * byte =
        let mutable status = 0uy

        if state.Pulse1.LengthCounter > 0 then
            status <- status ||| 0x01uy

        if state.Pulse2.LengthCounter > 0 then
            status <- status ||| 0x02uy

        if state.Triangle.LengthCounter > 0 then
            status <- status ||| 0x04uy

        if state.Noise.LengthCounter > 0 then
            status <- status ||| 0x08uy

        if state.Dmc.BytesRemaining > 0 then
            status <- status ||| 0x10uy

        if state.FrameIrq then
            status <- status ||| 0x40uy

        if state.Dmc.Irq then
            status <- status ||| 0x80uy

        { state with FrameIrq = false }, status

    /// フレーム / DMC IRQ がアサートされているか。Machine が CPU IRQ ラインに OR する。
    let irqAsserted (state: ApuState) : bool = state.FrameIrq || state.Dmc.Irq

    // --- サンプル生成 ---

    [<Literal>]
    let private ApuClockHz = 1_789_773L // NTSC CPU/APU クロック

    [<Literal>]
    let private OutHz = 44_100L // 出力サンプリングレート

    /// 現在のチャンネル出力を非線形ミキサーで合成し int16 PCM に変換する。
    let private currentSample (state: ApuState) : int16 =
        let m =
            Mixer.mix
                (PulseChannel.output state.Pulse1)
                (PulseChannel.output state.Pulse2)
                (TriangleChannel.output state.Triangle)
                (NoiseChannel.output state.Noise)
                (DmcChannel.output state.Dmc)

        let clamped =
            if m < 0.0 then 0.0
            elif m > 1.0 then 1.0
            else m

        int16 (clamped * 32767.0)

    /// 出力レートを累積し、CPU クロック分を超えるごとに 1 サンプルをリングバッファへ push する。
    /// （毎サイクル +OutHz、acc >= ApuClockHz で emit。平均 OutHz/ApuClockHz ≈ 1/40.6 サイクルに 1 個。
    /// 1 フレーム ~734 サンプル @60.0988fps。）
    /// tickCpuCycle 末尾で呼ぶ（チャンネル更新後の state を使う＝サンプル点が 1 サイクルずれない）。
    let private sampleTick (state: ApuState) : ApuState =
        let mutable acc = state.SampleAcc + OutHz
        let mutable write = state.PcmWrite
        let mutable count = state.PcmCount

        while acc >= ApuClockHz do
            let w', c' = AudioBuffer.push state.PcmBuffer write count (currentSample state)
            write <- w'
            count <- c'
            acc <- acc - ApuClockHz

        { state with
            SampleAcc = acc
            PcmWrite = write
            PcmCount = count }

    /// PCM リングバッファの未読分を取り出し、バッファを空にする（drainAudio 実装用）。
    let drainPcm (state: ApuState) : ApuState * int16[] =
        let samples = AudioBuffer.drain state.PcmBuffer state.PcmWrite state.PcmCount
        { state with PcmCount = 0 }, samples

    /// 1 CPU サイクル APU を進める。フレームカウンタを刻み、APU サイクルごとに Pulse タイマを、
    /// フレームイベントで quarter/half クロックを配る。末尾でサンプルを生成する。
    let tickCpuCycle (state: ApuState) : ApuState =
        let struct (fc, ev) = FrameCounter.tick state.FrameCounter

        let frameIrq = if ev.Irq && not fc.IrqInhibit then true else state.FrameIrq

        // APU サイクル（2 CPU サイクルごと）で Pulse / Noise タイマをクロック
        let apuCycle = not state.EvenCycle

        let p1 =
            if apuCycle then
                PulseChannel.clockTimer state.Pulse1
            else
                state.Pulse1

        let p2 =
            if apuCycle then
                PulseChannel.clockTimer state.Pulse2
            else
                state.Pulse2

        let noise =
            if apuCycle then
                NoiseChannel.clockTimer state.Noise
            else
                state.Noise

        // Triangle / DMC タイマは CPU レート（毎サイクル）
        let triangle = TriangleChannel.clockTimer state.Triangle
        let dmc = DmcChannel.clockTimer state.Dmc

        let withTimers =
            { state with
                FrameCounter = fc
                FrameIrq = frameIrq
                EvenCycle = not state.EvenCycle
                Pulse1 = p1
                Pulse2 = p2
                Triangle = triangle
                Noise = noise
                Dmc = dmc }

        let withQuarter = if ev.Quarter then clockQuarter withTimers else withTimers
        let withHalf = if ev.Half then clockHalf withQuarter else withQuarter
        // チャンネル更新後の state でサンプルを生成する
        sampleTick withHalf

    /// cpuCycles 分まとめて APU を進める（Bus.endCpuStep 相当・Machine.stepOnce から呼ぶ）。
    let tickCycles (state: ApuState) (cpuCycles: int) : ApuState =
        let mutable s = state

        for _ in 1..cpuCycles do
            s <- tickCpuCycle s

        s

    // --- DMC メモリリーダ（Bus が CPU メモリからバイトを供給する） ---

    /// DMC がサンプルバイトを要求しているか。
    let dmcNeedsByte (state: ApuState) : bool = DmcChannel.needsByte state.Dmc

    /// DMC が次に読むべき CPU アドレス。
    let dmcAddress (state: ApuState) : uint16 = DmcChannel.currentAddress state.Dmc

    /// Bus が読んだバイトを DMC に供給する。
    let dmcProvideByte (state: ApuState) (b: byte) : ApuState =
        { state with
            Dmc = DmcChannel.provideByte state.Dmc b }
