// MiniNes.Frontend: MiniNes のフレームをウィンドウに 60fps で映す。
// 第5部この章では「上映」のみ（入力は次章）。ROM はコマンドライン引数で受け取る。
module MiniNes.Frontend.Program

open System
open System.IO
open Silk.NET.Maths
open Silk.NET.Windowing
open Silk.NET.OpenGL
open Silk.NET.Input
open MiniNes.Machine

[<EntryPoint>]
let main argv =
    if argv.Length < 1 then
        eprintfn "使い方: MiniNes.Frontend <ROMファイル.nes>"
        1
    else

    let rom = File.ReadAllBytes argv.[0]

    let mutable options = WindowOptions.Default
    options.Size <- Vector2D<int>(512, 480) // NES 256×240 の 2 倍
    options.Title <- sprintf "MiniNes - %s" (Path.GetFileName argv.[0])
    options.VSync <- false // VSync ではなく更新レート制限で 60fps を作る（モニタ依存を避ける）
    options.UpdatesPerSecond <- 60.0
    options.FramesPerSecond <- 60.0

    let window = Window.Create options

    // GL リソースはコンテキスト生成後（OnLoad）に初期化する。
    let mutable renderer = Unchecked.defaultof<GlRenderer>
    // GL リソースと同じく、入力コンテキストもウィンドウ生成後（OnLoad）に初期化する。
    let mutable input = Unchecked.defaultof<Silk.NET.Input.IInputContext>
    let mutable keyboard = Unchecked.defaultof<Silk.NET.Input.IKeyboard>
    // 不変レコードの世界（Machine）と可変な外界（ウィンドウループ）の境界を、この 1 変数に閉じ込める。
    let mutable m = loadRom rom

    // Silk.NET のイベントは Action 系の非標準型のため、F# では add_* メソッドで購読する
    // （素のラムダは型推論が通らずビルドエラーになるため Action で明示ラップする）。
    window.add_Load (
        Action(fun () ->
            let gl = GL.GetApi window
            renderer <- new GlRenderer(gl)
            input <- window.CreateInput()
            keyboard <- input.Keyboards.[0])
    )

    window.add_Update (
        Action<float>(fun _ ->
            // キーボード読み → パッド注入 → 1 フレーム実行（入力粒度はフレーム単位）
            let buttons = Input.readButtons keyboard
            m <- runFrame (setButtons m buttons)
            // Esc で終了
            if keyboard.IsKeyPressed Key.Escape then
                window.Close())
    )

    window.add_Render (Action<float>(fun _ -> renderer.Render(renderToRgba m)))

    window.add_FramebufferResize (Action<Vector2D<int>>(fun size -> renderer.Resize(size.X, size.Y)))

    window.Run()
    0
