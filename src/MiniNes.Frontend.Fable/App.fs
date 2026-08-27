// ============================================================================
// MiniNes.Frontend.Fable — ブラウザ版（Fable: F# → JS）
//
// ■ 起動方法（このディレクトリ tutorial/src/MiniNes.Frontend.Fable で実行）
// 初回のみ:  npm install
// 開発サーバ: npm run dev
// → dotnet fable watch . -o build --run vite
// （F# を JS へ透過コンパイルしつつ Vite dev サーバが起動。
// ブラウザで http://localhost:5173/ を開く。F# 保存で再コンパイル）
// 本番ビルド: npm run build
// → dotnet fable . -o build && vite build → dist/
//
// ■ 前提
// - Node.js / npm（Vite 用）
// - dotnet ローカルツール Fable（.config/dotnet-tools.json 管理。
// リポジトリルートで `dotnet tool restore` すれば入る）
//
// 描画ホットパス（お手本と同型）:
// FrameBuffer(ARGB uint32[]) → Uint32Array ビューへ 1 画素 1 書き → putImageData
// renderToRgba（byte[] 新規 + 4 倍ループ）は使わない（JS で FPS が落ちる）
// ============================================================================
module MiniNes.Frontend.Fable.App

open Browser.Dom
open Browser.Types
open Fable.Core
open Fable.Core.JsInterop
open MiniNes
open MiniNes.Machine
open MiniNes.Input
open MiniNes.Frontend.Fable.Interop
open System.Collections.Generic

module NesAudio = MiniNes.Frontend.Fable.Audio

// 画面に出る字。**`<html lang>` を見て選ぶ。**
//
// ★body.md（静的な字）を英語にしても、ここを通っていない文字列は
//   **押した瞬間に日本語で出る。** body.md を数える検査は緑のままなので、
//   焼いて押すまで気づけない。2026-08-25 まで実際にその状態だった。
//
// ★ビルドは 1 本のまま。`--define` で 2 回焼くと Fable が 2 回走って束も 2 つになる。
//   `vite.config.js` の contentPlugin が `--mode en` のときに lang を en へ書き換えるので、
//   **同じ JS が dist と dist-en の両方で正しい言語を出す。**
//
// ★`sprintf` の書式は literal でないと型が付かないので、**両方を組み立ててから選ぶ**。
//   `L.pick (sprintf "セーブしました（%s）" n) (sprintf "Saved (%s)" n)` の形。
//   どちらも組み立てるが、押したときにしか通らない経路なので測るまでもない。
//
// ★ja の字は本が逐語で引いている。
//   「セーブしました」「セーブデータがありません」は本文と図に出ているので、
//   **ja 側は書き換えないこと。** 英語を足すだけ。
module private L =
    let private isEn = document.documentElement.lang.StartsWith "en"
    let pick (ja: string) (en: string) : string = if isEn then en else ja

let private canvas = document.getElementById "screen" :?> HTMLCanvasElement
let private ctx = canvas.getContext_2d ()
// ImageData と uint32 ビューは起動時に 1 回だけ（毎フレ new しない）
let private img = ctx.createImageData (256.0, 240.0)
let private imgU32 = u32View img

// ロード済み機械（None の間は黒画面）
let mutable private machine: Machine option = None

// 現在の ROM 名（localStorage キー用・拡張子除去後）
let mutable private currentRomName = "hello"

// 押下中キー
let private down = HashSet<string>()

// 第5部 Silk と同じ配置: Z=B / X=A
let private keyMap: (string * NesButton) list =
    [ "KeyZ", B
      "KeyX", A
      "ShiftRight", Select
      "Enter", Start
      "ArrowUp", Up
      "ArrowDown", Down
      "ArrowLeft", Left
      "ArrowRight", Right ]

let private readButtons () : byte =
    InputMapper.readPolled keyMap (fun code -> down.Contains code)

/// FrameBuffer(ARGB) → canvas（32bit blit・お手本 Interop.blitFrame の初期版と同じ形）
let private blitMachine (m: Machine) : unit =
    let fb = frameBuffer m

    if fb.Length = 256 * 240 then
        blitFrame ctx img imgU32 fb

let private status (msg: string) : unit =
    match document.getElementById "status" with
    | null -> ()
    | el -> el.textContent <- msg

let private stripExt (name: string) : string =
    let i = name.LastIndexOf '.'
    if i > 0 then name.Substring(0, i) else name

// ===== save-state（localStorage・1 枠固定）=====
// お手本の簡約: 複数スロットは持たない。F5 はブラウザ再読込なので使わない。
// 操作: Shift+S=セーブ / Shift+L=ロード（Silk の F5/F9 に相当）

let private storageKey () =
    sprintf "minines:savestate:%s" currentRomName

/// byte[] → base64（大きい配列はチャンク btoa）
let private bytesToBase64 (bytes: byte[]) : string =
    emitJsExpr
        bytes
        "(() => { let s = ''; const CH = 0x8000; for (let i = 0; i < $0.length; i += CH) { s += String.fromCharCode.apply(null, $0.subarray(i, i + CH)); } return btoa(s); })()"

let private base64ToBytes (b64: string) : byte[] =
    emitJsExpr b64 "Uint8Array.from(atob($0), c => c.charCodeAt(0))"

/// SaveError を表示言語の字にする。
/// ワイルドカードを書かないこと。ケースを足してここを直し忘れると FS0025 で止まる
/// （TreatWarningsAsErrors なのでエラー）。
let private saveErrorText (e: SaveError) : string =
    match e with
    | RomNotLoaded -> L.pick "ROM がロードされていません（Cart が無い）" "No ROM is loaded (no Cart)"
    | PpuNotInitialized -> L.pick "PPU が初期化されていません" "The PPU is not initialized"
    | RomMismatch ->
        L.pick
            "セーブの ROM が現在ロード中の ROM と一致しません（別 ROM のセーブは適用できません）"
            "The save's ROM does not match the currently loaded ROM (a save from another ROM cannot be applied)"
    | FormatVersionMismatch(actual, expected) ->
        L.pick
            (sprintf "セーブフォーマット版が不一致: %d（期待 %d）" actual expected)
            (sprintf "Save format version mismatch: %d (expected %d)" actual expected)
    | UnsupportedMapperKind kind ->
        L.pick (sprintf "未対応の Mapper Kind: %d" kind) (sprintf "Unsupported mapper kind: %d" kind)
    | DeserializeFailed reason ->
        L.pick
            (sprintf "セーブデータのデシリアライズに失敗: %s" reason)
            (sprintf "Failed to deserialize the save data: %s" reason)

// ex.Message はブラウザ（localStorage / atob）が出す字なので訳せない。
let private saveState () : unit =
    match machine with
    | None -> status (L.pick "セーブ失敗: ROM がありません" "Save failed: no ROM loaded")
    | Some m ->
        match SaveState.toDto m with
        | Error e ->
            let t = saveErrorText e
            status (L.pick (sprintf "セーブ失敗: %s" t) (sprintf "Save failed: %s" t))
        | Ok dto ->
            try
                let dto' = { dto with RomName = currentRomName }
                let b64 = bytesToBase64 (SaveState.serialize dto')
                (emitJsExpr (storageKey (), b64) "localStorage.setItem($0, $1)": unit)
                status (L.pick (sprintf "セーブしました（%s）" currentRomName) (sprintf "Saved (%s)" currentRomName))
            with ex ->
                status (L.pick (sprintf "セーブ失敗: %s" ex.Message) (sprintf "Save failed: %s" ex.Message))

let private loadState () : unit =
    match machine with
    | None -> status (L.pick "ロード失敗: ROM がありません" "Load failed: no ROM loaded")
    | Some m ->
        match (emitJsExpr (storageKey ()) "localStorage.getItem($0)": string) with
        | null -> status (L.pick "セーブデータがありません" "No save data")
        | b64 ->
            try
                match SaveState.deserialize (base64ToBytes b64) with
                | Error e ->
                    let t = saveErrorText e
                    status (L.pick (sprintf "ロード失敗: %s" t) (sprintf "Load failed: %s" t))
                | Ok dto ->
                    match SaveState.applyDto m dto with
                    | Error e ->
                        let t = saveErrorText e
                        status (L.pick (sprintf "ロード失敗: %s" t) (sprintf "Load failed: %s" t))
                    | Ok m' ->
                        machine <- Some m'

                        status (
                            L.pick (sprintf "ロードしました（%s）" currentRomName) (sprintf "Loaded (%s)" currentRomName)
                        )
            with ex ->
                status (L.pick (sprintf "ロード失敗: %s" ex.Message) (sprintf "Load failed: %s" ex.Message))

// ★ここの 2 つは **ja 版でも英語が出ていた**（"ROM loaded: hello.nes"）。
//   L.pick を通すついでに日本語を足してある。本はこの字を引いていない。
let private loadRomBytes (bytes: byte[]) (label: string) : unit =
    try
        machine <- Some(loadRom bytes)
        currentRomName <- stripExt label
        status (L.pick (sprintf "ROM を読み込みました: %s" label) (sprintf "ROM loaded: %s" label))
        NesAudio.resume ()
    with ex ->
        machine <- None

        status (
            L.pick (sprintf "ROM の読み込みに失敗: %s" ex.Message) (sprintf "ROM load failed: %s" ex.Message)
        )

/// 同梱 hello.nes（あれば）を自動ロード
//
// ★字は F# 側で選んで `$0` で渡す。JS テンプレートの中に直に書くと L.pick を通せない。
//   **ここだけリテラルが JS 文字列の中に入るので、ソースを見る検査からも隠れる。**
let private tryLoadBundled () : unit =
    emitJsStatement
        (L.pick "ROM を開いてください（hello.nes 自動ロードなし）" "Open a ROM (hello.nes was not auto-loaded)")
        """
      const url = (import.meta.env.BASE_URL || './') + 'assets/hello.nes';
      fetch(url).then(r => {
        if (!r.ok) throw new Error('hello.nes not found');
        return r.arrayBuffer();
      }).then(buf => {
        const u8 = new Uint8Array(buf);
        window.dispatchEvent(new CustomEvent('minines-rom', { detail: { bytes: u8, name: 'hello.nes' } }));
      }).catch(() => {
        const s = document.getElementById('status');
        if (s) s.textContent = $0;
      });
    """

// 診断（1 秒ごと logStats）
let mutable private statFrames = 0
let mutable private statTopups = 0
let mutable private statLastLog = 0.0

/// 1 フレーム分: 入力 → runFrame → drainAudio → push
let private stepEmulation () : unit =
    match machine with
    | None -> ()
    | Some m0 ->
        let buttons = readButtons ()
        let m1 = runFrame (setButtons m0 buttons)
        let m2, pcm = drainAudio m1
        machine <- Some m2
        NesAudio.push pcm

let private onFrame (now: float) : unit =
    match machine with
    | None -> ()
    | Some _ ->
        stepEmulation ()

        // 音声クロック駆動の追い足し（充填が薄い rAF だけ最大 1 フレーム余分）
        if NesAudio.needTopUp () then
            stepEmulation ()
            statTopups <- statTopups + 1

        match machine with
        | Some m -> blitMachine m
        | None -> ()

        statFrames <- statFrames + 1

        if now - statLastLog >= 1000.0 then
            NesAudio.logStats now statFrames statTopups
            statFrames <- 0
            statTopups <- 0
            statLastLog <- now

    emitJsStatement () "window.requestAnimationFrame((t) => { window.__mininesOnFrame(t); });"

// キーボード
window.addEventListener (
    "keydown",
    fun (ev: Event) ->
        let ke = ev :?> KeyboardEvent
        NesAudio.resume ()

        // Shift+S / Shift+L = クイックセーブ/ロード（F5 はブラウザ再読込なので使わない）
        if ke.shiftKey && ke.code = "KeyS" then
            ke.preventDefault ()
            saveState ()
        elif ke.shiftKey && ke.code = "KeyL" then
            ke.preventDefault ()
            loadState ()
        else
            down.Add ke.code |> ignore

            if ke.code.StartsWith "Arrow" then
                ke.preventDefault ()
)

window.addEventListener (
    "keyup",
    fun (ev: Event) ->
        let ke = ev :?> KeyboardEvent
        down.Remove ke.code |> ignore
)

// file picker（ダイアログ中は suspend）
let private romInput = document.getElementById "rom" :?> HTMLInputElement

romInput.addEventListener ("click", fun (_: Event) -> NesAudio.suspend ())

romInput.addEventListener (
    "change",
    fun (_: Event) ->
        NesAudio.resume ()

        match romInput.files with
        | null -> ()
        | files when files.length < 1 -> ()
        | files ->
            let file = files.[0]

            emitJsStatement
                file
                """
          $0.arrayBuffer().then(buf => {
            const u8 = new Uint8Array(buf);
            window.dispatchEvent(new CustomEvent('minines-rom', { detail: { bytes: u8, name: $0.name } }));
          });
        """
)

window.addEventListener (
    "minines-rom",
    fun (ev: Event) ->
        let detail: obj = emitJsExpr ev "$0.detail"
        let name: string = emitJsExpr detail "$0.name"
        let u8: byte[] = emitJsExpr detail "$0.bytes"
        loadRomBytes u8 name
)

// クリックでも autoplay 解除
window.addEventListener ("pointerdown", fun (_: Event) -> NesAudio.resume ())

// Save / Load ボタン
let private bindBtn (id: string) (action: unit -> unit) =
    match document.getElementById id with
    | null -> ()
    | el -> el.addEventListener ("click", fun (_: Event) -> action ())

bindBtn "save" saveState
bindBtn "load" loadState

emitJsStatement (System.Action<float>(fun t -> onFrame t)) "window.__mininesOnFrame = $0;"

NesAudio.init ()
status "Loading…"
tryLoadBundled ()
emitJsStatement () "window.requestAnimationFrame((t) => { window.__mininesOnFrame(t); });"
