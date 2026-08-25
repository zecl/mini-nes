// MiniNes.Frontend: MiniNes のフレームをウィンドウに 60fps で映す。
// 第7部: F5=セーブ / F9=ロード（お手本の saveSlot/loadSlot 簡約）。
module MiniNes.Frontend.Program

open System
open System.IO
open Silk.NET.Maths
open Silk.NET.Windowing
open Silk.NET.OpenGL
open Silk.NET.Input
open MiniNes
open MiniNes.Machine

/// セーブ先 dir（お手本の SavePaths の教材版・共有先が無いので Frontend 内に閉じる）。
let private savesDir () =
    let env = Environment.GetEnvironmentVariable "MININES_SAVES_DIR"

    match env with
    | null ->
        Path.Combine(
            Environment.GetFolderPath Environment.SpecialFolder.LocalApplicationData,
            "minines",
            "saves"
        )
    | v when String.IsNullOrWhiteSpace v ->
        Path.Combine(
            Environment.GetFolderPath Environment.SpecialFolder.LocalApplicationData,
            "minines",
            "saves"
        )
    | v -> v

/// SaveError をコンソールに出す字にする。このフロントは日本語だけ。
/// ワイルドカードを書かないこと。ケースを足してここを直し忘れると FS0025 で止まる。
let private saveErrorText (e: SaveError) : string =
    match e with
    | RomNotLoaded -> "ROM がロードされていません（Cart が無い）"
    | PpuNotInitialized -> "PPU が初期化されていません"
    | RomMismatch -> "セーブの ROM が現在ロード中の ROM と一致しません（別 ROM のセーブは適用できません）"
    | FormatVersionMismatch(actual, expected) -> sprintf "セーブフォーマット版が不一致: %d（期待 %d）" actual expected
    | UnsupportedMapperKind kind -> sprintf "未対応の Mapper Kind: %d" kind
    | DeserializeFailed reason -> sprintf "セーブデータのデシリアライズに失敗: %s" reason

/// 現在の状態をスロットへ保存。失敗しても Machine は触らない（Silk saveSlot 同型）。
let private saveSlot (romName: string) (m: Machine) : unit =
    match SaveState.toDto m with
    | Error e -> eprintfn "SAVE FAILED: %s" (saveErrorText e)
    | Ok dto ->
        try
            let dir = savesDir ()
            Directory.CreateDirectory dir |> ignore
            let path = Path.Combine(dir, SaveState.slotFileName romName 1)
            let dto' = { dto with RomName = romName }
            File.WriteAllBytes(path, SaveState.serialize dto')
            eprintfn "SAVED SLOT 1 -> %s" path
        with ex ->
            eprintfn "SAVE FAILED: %s" ex.Message

/// スロットから読み込み。失敗時は旧 Machine を返す（Silk loadSlot 同型）。
let private loadSlot (romName: string) (m: Machine) : Machine =
    let path = Path.Combine(savesDir (), SaveState.slotFileName romName 1)

    if not (File.Exists path) then
        eprintfn "SLOT 1 IS EMPTY"
        m
    else
        match SaveState.deserialize (File.ReadAllBytes path) with
        | Error e ->
            eprintfn "LOAD FAILED: %s" (saveErrorText e)
            m
        | Ok dto ->
            match SaveState.applyDto m dto with
            | Error e ->
                eprintfn "LOAD FAILED: %s" (saveErrorText e)
                m
            | Ok m' ->
                eprintfn "LOADED SLOT 1 <- %s" path
                m'

[<EntryPoint>]
let main argv =
    if argv.Length < 1 then
        eprintfn "使い方: dotnet run -c Release --project src/MiniNes.Frontend -- <ROMファイル.nes>"
        eprintfn "  F5=セーブ(slot1)  F9=ロード  Esc=終了"
        1
    else

    let romPath = argv.[0]

    let romName =
        // string を通すのは、GetFileName が null を返しうるかの扱いが SDK の版で違うため
        match string (Path.GetFileName romPath) with
        | "" -> "rom.nes"
        | n -> n

    let rom = File.ReadAllBytes romPath

    let mutable options = WindowOptions.Default
    options.Size <- Vector2D<int>(512, 480) // NES 256×240 の 2 倍
    options.Title <- sprintf "MiniNes - %s" romName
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
    // 音声プレイヤー（OpenAL）。初期化失敗時は None＝無音で続行する（クラッシュしない）。
    let mutable player: AudioPlayer option = None
    // F5/F9 のエッジ検出（押しっぱなしで毎フレーム save/load しない）
    let mutable prevF5 = false
    let mutable prevF9 = false

    let recreateAudio () =
        player
        |> Option.iter (fun p -> (p :> IDisposable).Dispose())

        match AudioPlayer.tryCreate 44100 with
        | Ok p -> player <- Some p
        | Error msg ->
            player <- None
            eprintfn "音声初期化に失敗（無音で続行）: %s" msg

    // Silk.NET のイベントは Action 系の非標準型のため、F# では add_* メソッドで購読する
    // （素のラムダは型推論が通らずビルドエラーになるため Action で明示ラップする）。
    window.add_Load (
        Action(fun () ->
            let gl = GL.GetApi window
            renderer <- new GlRenderer(gl)
            input <- window.CreateInput()
            keyboard <- input.Keyboards.[0]
            recreateAudio ())
    )

    window.add_Update (
        Action<float>(fun _ ->
            // セーブ/ロードは runFrame の前に処理（そのフレームはロード後状態から進む）
            let f5 = keyboard.IsKeyPressed Key.F5
            let f9 = keyboard.IsKeyPressed Key.F9

            if f5 && not prevF5 then
                saveSlot romName m

            if f9 && not prevF9 then
                m <- loadSlot romName m
                // ロード後は古い PCM を捨てて OpenAL を詰め直す（Silk の ClearAndPause+prime 簡約）
                recreateAudio ()

            prevF5 <- f5
            prevF9 <- f9

            // キーボード読み → パッド注入 → 1 フレーム実行（入力粒度はフレーム単位）
            let buttons = Input.readButtons keyboard
            m <- runFrame (setButtons m buttons)
            // 1 フレーム分の PCM（≈734 サンプル）をスピーカーへ流す（player が無い環境では捨てる）。
            let m', samples = drainAudio m
            m <- m'
            match player with
            | Some p -> p.Feed samples
            | None -> ()
            // Esc で終了
            if keyboard.IsKeyPressed Key.Escape then
                window.Close())
    )

    // ウィンドウを閉じるとき音声プレイヤーを破棄する。
    // Dispose は明示的インターフェース実装ゆえ p.Dispose() は不可＝IDisposable へキャストして呼ぶ。
    window.add_Closing (Action(fun () -> player |> Option.iter (fun p -> (p :> System.IDisposable).Dispose())))

    window.add_Render (Action<float>(fun _ -> renderer.Render(renderToRgba m)))

    window.add_FramebufferResize (Action<Vector2D<int>>(fun size -> renderer.Resize(size.X, size.Y)))

    window.Run()
    0
