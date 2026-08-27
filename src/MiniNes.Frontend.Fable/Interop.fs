/// canvas 描画の薄い相互運用（お手本の Interop の初期版と同じ形）。
/// MiniNes の FrameBuffer(ARGB uint32[]) を ImageData へ 32bit 単位で書く。
/// 毎フレーム renderToRgba（byte[] 新規確保＋4 倍ループ）すると JS では FPS が死ぬ。
module MiniNes.Frontend.Fable.Interop

open Browser.Types
open Fable.Core.JsInterop

/// ImageData.data.buffer 上に uint32 ビューを作る（1 画素 1 書き込み用）。
/// Fable では uint32[] は JS の Uint32Array そのものなので、生成したビューを
/// そのまま F# 配列として添字アクセスできる。
let u32View (img: ImageData) : uint32[] =
    emitJsExpr img "new Uint32Array($0.data.buffer)"

/// FrameBuffer(ARGB 256×240) を ImageData に変換して canvas に描画する。
/// canvas の ImageData は little-endian の 0xAABBGGRR ＝ ARGB(0xAARRGGBB) とは
/// R と B が入れ替わる。α は 0xFF 固定。
/// view は起動時に 1 回作った Uint32Array を使い回す（毎フレ new しない）。
/// お手本はその後、ARGB → ABGR の入れ替えをシステムパレット側へ動かし、blit を
/// Uint32Array.set の一括コピーにした（61,440 回/コマ → 64 色ぶん 1 回）。
/// MiniNes は Palette.nesColors を module から直接引く形なので、差し替える口が無い。
/// ここは教材の範囲として画素ごとの入れ替えのままにしてある。
let blitFrame (ctx: CanvasRenderingContext2D) (img: ImageData) (view: uint32[]) (frame: uint32[]) : unit =
    let n = frame.Length
    let mutable i = 0

    while i < n do
        let p = frame.[i]
        // ARGB -> ABGR: R((p>>>16)&0xFF) と B(p&0xFF) を入れ替え、G はそのまま、α=0xFF
        let r = (p >>> 16) &&& 0xFFu
        let g = p &&& 0xFF00u
        let b = (p &&& 0xFFu) <<< 16
        view.[i] <- 0xFF000000u ||| b ||| g ||| r
        i <- i + 1

    ctx.putImageData (img, 0.0, 0.0)
