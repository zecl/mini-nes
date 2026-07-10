// OpenAL が鳴る環境かを 1 秒の正弦波で確認する（NES とは無関係の素振り）。
// 使い方: dotnet fsi tutorial/check-openal.fsx
// 実装は模範解答 AudioPlayer.fs の初期化手順（OpenDevice→CreateContext→MakeCurrent→GenSource）を
// 単発バッファに簡約したもの（ストリーミング無し・BufferData→SourcePlay→sleep→Dispose）。
// ビルド済み DLL 参照は不要＝この 1 ファイルで自己完結する。
#r "nuget: Silk.NET.OpenAL, 2.23.0"
#r "nuget: Silk.NET.OpenAL.Soft.Native, 1.23.1"

open System
open System.Threading
open Silk.NET.OpenAL
open Microsoft.FSharp.NativeInterop

#nowarn "9" // unmanaged ポインタ（OpenAL の Device*/Context*）操作のため

// 440Hz 正弦波 1 秒（44.1kHz int16 モノラル）を生成する。
let sampleRate = 44100
let freq = 440.0

let samples =
    Array.init sampleRate (fun i ->
        let t = float i / float sampleRate
        int16 (sin (2.0 * Math.PI * freq * t) * 20000.0))

// OpenAL 初期化（模範解答 AudioPlayer.tryCreate と同じ手順）。
let alc = ALContext.GetApi()
let al = AL.GetApi()
let device = alc.OpenDevice("")

if NativePtr.toNativeInt device = IntPtr.Zero then
    eprintfn "OpenAL デバイスを開けませんでした"
    exit 1

let context = alc.CreateContext(device, NativePtr.nullPtr<int>)
alc.MakeContextCurrent context |> ignore
al.GetError() |> ignore // 初期エラーをクリア

// 単発バッファに正弦波を流し込んで再生する（ストリーミングは AudioPlayer.fs の役目）。
let source = al.GenSource()
let buffer = al.GenBuffer()
al.BufferData(buffer, BufferFormat.Mono16, samples, sampleRate)
al.SetSourceProperty(source, SourceInteger.Buffer, int buffer)
al.SetSourceProperty(source, SourceFloat.Gain, 1.0f)
al.SourcePlay source

printfn "440Hz を 1 秒鳴らします…（ポーと聞こえれば OpenAL は動作しています）"
Thread.Sleep 1100

// 後片付け（模範解答 IDisposable.Dispose と同じ順）。
al.SourceStop source
al.DeleteSource source
al.DeleteBuffer buffer
alc.DestroyContext context
alc.CloseDevice device |> ignore
printfn "完了"
