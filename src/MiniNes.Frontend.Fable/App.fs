// ============================================================================
// MiniNes.Frontend.Fable — ブラウザ版（Fable: F# → JS）
//
// 起動（このディレクトリで）:
//   初回: npm install
//   開発: npm run dev  → http://localhost:5173/
//   本番: npm run build → dist/
//
// 前提: リポジトリルートで `dotnet tool restore`（Fable）
//
// 描画ホットパス（お手本と同型）:
//   FrameBuffer(ARGB uint32[]) → Uint32Array ビューへ 1 画素 1 書き → putImageData
//   ★renderToRgba（byte[] 新規 + 4 倍ループ）は使わない（JS で FPS が落ちる）
// ============================================================================
module MiniNes.Frontend.Fable.App

open Browser.Dom
open Browser.Types
open Fable.Core
open Fable.Core.JsInterop
open MiniNes.Machine
open MiniNes.Input
open MiniNes.Frontend.Fable.Interop
open System.Collections.Generic

module NesAudio = MiniNes.Frontend.Fable.Audio

let private canvas = document.getElementById "screen" :?> HTMLCanvasElement
let private ctx = canvas.getContext_2d ()
// ImageData と uint32 ビューは起動時に 1 回だけ（毎フレ new しない）
let private img = ctx.createImageData (256.0, 240.0)
let private imgU32 = u32View img

// ロード済み機械（None の間は黒画面）
let mutable private machine: Machine option = None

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

/// FrameBuffer(ARGB) → canvas（32bit blit・お手本 Interop.blitFrame と同型）
let private blitMachine (m: Machine) : unit =
    let fb = frameBuffer m

    if fb.Length = 256 * 240 then
        blitFrame ctx img imgU32 fb

let private status (msg: string) : unit =
    match document.getElementById "status" with
    | null -> ()
    | el -> el.textContent <- msg

let private loadRomBytes (bytes: byte[]) (label: string) : unit =
    try
        machine <- Some(loadRom bytes)
        status (sprintf "ROM loaded: %s" label)
        NesAudio.resume ()
    with ex ->
        machine <- None
        status (sprintf "ROM load failed: %s" ex.Message)

/// 同梱 hello.nes（あれば）を自動ロード
let private tryLoadBundled () : unit =
    emitJsStatement
        ()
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
        if (s) s.textContent = 'ROM を開いてください（hello.nes 自動ロードなし）';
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
        down.Add ke.code |> ignore
        NesAudio.resume ()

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

emitJsStatement (System.Action<float>(fun t -> onFrame t)) "window.__mininesOnFrame = $0;"

NesAudio.init ()
status "Loading…"
tryLoadBundled ()
emitJsStatement () "window.requestAnimationFrame((t) => { window.__mininesOnFrame(t); });"
