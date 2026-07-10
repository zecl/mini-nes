namespace MiniNes.Frontend

open System
open System.Collections.Generic
open Silk.NET.OpenAL
open Microsoft.FSharp.NativeInterop

#nowarn "9" // unmanaged ポインタ（OpenAL の Device*/Context*）操作のため

/// Silk.NET.OpenAL で Machine.drainAudio の PCM（44.1kHz モノラル 16bit）をスピーカーへ流す
/// プレイヤー。8 本のバッファをリングにしてフレーム単位でストリーミングする。
/// 初期化失敗時は tryCreate が Error を返し、呼び出し側が無音で続行する（クラッシュしない）。
///
/// ★模範解答の AudioPlayer.fs の Feed / tryCreate / Dispose と内部核（プリバッファ・
/// 枯渇復帰）のみを移植。ポーズ / 早送り / バンド制御（Pause / Resume / Cushion / CushionControl）は
/// 教材 Frontend が使わないため省略した（完全版はデバッガ編＝模範解答の FsNes.Core を参照）。
type AudioPlayer
    private
    (
        alc: ALContext,
        al: AL,
        device: nativeptr<Device>,
        context: nativeptr<Context>,
        source: uint,
        buffers: uint[],
        sampleRate: int
    ) =

    // 未キュー（空き）バッファのプール。初期は全 8 本。
    let freeBuffers = Queue<uint>(buffers)
    let mutable disposed = false
    let mutable started = false // 一度でも再生開始したか（意図的停止と枯渇の区別用）

    // 単一バッファ queue 用の再利用スクラッチ。Feed は単一スレッド運用ゆえ再利用安全で、毎フレームの
    // [| buf |] アロケを避ける（OpenAL はキュー時に名前配列を同期コピーするため使い回して問題ない）。
    let queueScratch: uint[] = Array.zeroCreate 1

    /// ソースの int プロパティ取得の定型を集約する。
    let getSourceInt (prop: GetSourceInteger) =
        let mutable v = 0
        al.GetSourceProperty(source, prop, &v)
        v

    /// 再生済みバッファを回収して空きプールへ戻す。
    let unqueueProcessed () =
        let processed = getSourceInt GetSourceInteger.BuffersProcessed

        if processed > 0 then
            let recycled = Array.zeroCreate<uint> processed
            al.SourceUnqueueBuffers(source, recycled)

            for b in recycled do
                freeBuffers.Enqueue b

    let isPlaying () =
        getSourceInt GetSourceInteger.SourceState = int SourceState.Playing

    /// ソースを AL_INITIAL へ戻し、全バッファを空きプールへ復元する。
    /// ★既知の罠: 停止（AL_STOPPED）のまま再充填すると、積み直したバッファが即 processed 扱いで
    /// 回収され続け、queued が 1 から増えず再生が永久に再開しない。SourceRewind で AL_INITIAL に
    /// 戻してこれを防ぐ（枯渇復帰が使う）。
    let resetToInitial () =
        al.SourceStop source
        al.SetSourceProperty(source, SourceInteger.Buffer, 0) // 全バッファをソースから切り離す
        al.SourceRewind source // AL_STOPPED → AL_INITIAL（再充填で processed 誤回収を防ぐ）
        freeBuffers.Clear()

        for b in buffers do
            freeBuffers.Enqueue b

    /// PCM サンプル（int16 モノラル）を 1 チャンク（≒1 フレーム）キューする。
    member _.Feed(samples: int16[]) =
        if not disposed && samples.Length > 0 then
            unqueueProcessed ()

            // 枯渇検出: 再生中のはずが停止している = アンダーラン。クリーンに AL_INITIAL へ戻して
            // プリバッファをやり直す（停止ソースが積み直しを即 processed 回収して無音固着するのを防ぐ）。
            if started && not (isPlaying ()) then
                started <- false
                resetToInitial ()

            // サンプルをキュー（空きバッファがあれば）。空き無しならこのフレームは捨てる（途切れ回避優先）。
            if freeBuffers.Count > 0 then
                let buf = freeBuffers.Dequeue()
                al.BufferData(buf, BufferFormat.Mono16, samples, sampleRate)
                queueScratch.[0] <- buf
                al.SourceQueueBuffers(source, queueScratch)

            // プリバッファ: 全バッファが埋まり（= クッション確保）かつ停止中のときだけ再生開始/再開。
            // ★1 本だけで再生開始すると即枯渇するため、満杯になるまで貯めてから鳴らす（未再生下限維持）。
            if not started && freeBuffers.Count = 0 then
                al.SourcePlay source
                started <- true

    interface IDisposable with
        member _.Dispose() =
            if not disposed then
                disposed <- true
                al.SourceStop source
                unqueueProcessed ()
                al.DeleteSource source
                al.DeleteBuffers buffers
                alc.DestroyContext context
                alc.CloseDevice device |> ignore

    /// OpenAL を初期化して AudioPlayer を生成する。失敗時は理由文字列の Error。
    static member tryCreate(sampleRate: int) : Result<AudioPlayer, string> =
        try
            let alc = ALContext.GetApi()
            let al = AL.GetApi()
            let device = alc.OpenDevice("")

            if NativePtr.toNativeInt device = IntPtr.Zero then
                Error "OpenAL デバイスを開けませんでした"
            else
                let context = alc.CreateContext(device, NativePtr.nullPtr<int>)

                if NativePtr.toNativeInt context = IntPtr.Zero then
                    alc.CloseDevice device |> ignore
                    Error "OpenAL コンテキストを生成できませんでした"
                else
                    alc.MakeContextCurrent context |> ignore
                    al.GetError() |> ignore // 初期エラーをクリア

                    let source = al.GenSource()
                    // バッファ 8 本（≒133ms @44.1kHz・734 samples/frame）。プリバッファ（満杯まで貯めて
                    // から再生）と併用し、重い場面の供給ジッタ（GC ポーズ等）を吸収して枯渇を防ぐ。
                    let buffers = Array.init 8 (fun _ -> al.GenBuffer())
                    al.SetSourceProperty(source, SourceFloat.Gain, 1.0f)

                    Ok(new AudioPlayer(alc, al, device, context, source, buffers, sampleRate))
        with ex ->
            Error ex.Message
