// MiniNes.Frontend.Fable — Web Audio（お手本の Audio の簡約移植）
//
// 3 段構え（本番と同じ思想）:
//   1. worklet クッション + 直前サンプルホールド（public/pcm-worklet.js）
//   2. リング充填が薄い rAF だけ runFrame を 1 回追い足し（needTopUp）
//   3. 1 秒ごとの診断ログ（logStats）で fps / topup / buffered / underrun を見る
module MiniNes.Frontend.Fable.Audio

open Fable.Core.JsInterop

/// AudioContext + worklet。充填報告を main が読めるように buffered / underruns を持つ。
let init () : unit =
    emitJsStatement
        ()
        """
      window.__mininesAudio = { ctx: null, node: null, buffered: 0, underruns: 0 };
      const ctx = new (window.AudioContext || window.webkitAudioContext)({ sampleRate: 44100 });
      window.__mininesAudio.ctx = ctx;
      console.log('[MiniNes audio] sampleRate =', ctx.sampleRate, 'Hz, state =', ctx.state);
      ctx.audioWorklet.addModule((import.meta.env.BASE_URL || './') + 'pcm-worklet.js').then(() => {
        const node = new AudioWorkletNode(ctx, 'pcm-processor', { outputChannelCount: [1] });
        node.connect(ctx.destination);
        node.port.onmessage = (e) => {
          const a = window.__mininesAudio, m = e.data;
          if (m.t === 'c') a.buffered = m.v;
          else if (m.t === 'u') { a.underruns++; console.warn('[MiniNes audio] underrun #' + a.underruns); }
        };
        window.__mininesAudio.node = node;
      }).catch((e) => console.warn('[MiniNes audio] worklet failed', e));
    """

/// int16 PCM を worklet へ。suspended 中は捨てる（autoplay 制約・古い音の遅延再生を防ぐ）。
let push (samples: int16[]) : unit =
    emitJsStatement
        samples
        """
      const a = window.__mininesAudio;
      if (!a || !a.node || !a.ctx || a.ctx.state !== 'running' || $0.length === 0) return;
      const f = new Float32Array($0.length);
      for (let i = 0; i < $0.length; i++) f[i] = $0[i] / 32768;
      a.node.port.postMessage(f, [f.buffer]);
    """

/// ユーザージェスチャ後に呼ぶ（autoplay 解除）。
let resume () : unit =
    emitJsStatement () "const a = window.__mininesAudio; if (a && a.ctx && a.ctx.state === 'suspended') a.ctx.resume();"

/// ファイルダイアログ等のモーダル中に再生を止める（worklet 枯渇＝音割れを防ぐ）。
let suspend () : unit =
    emitJsStatement () "const a = window.__mininesAudio; if (a && a.ctx && a.ctx.state === 'running') a.ctx.suspend();"

/// この rAF で NES を 1 フレーム追い足しすべきか。
/// rAF≈60Hz と NES 60.0988fps の微差＋スキップでクッションが減るとき、
/// worklet 報告の充填が HIGH(4096) 未満なら最大 1 フレーム余分に回す。
let needTopUp () : bool =
    emitJsExpr
        ()
        "(() => { const a = window.__mininesAudio; return !!(a && a.node && a.ctx && a.ctx.state === 'running' && a.buffered < 4096); })()"

/// 1 秒ごとの診断（rAF 実レート / 追い足し / 充填 / underrun 累計）。
let logStats (_nowMs: float) (frames: int) (topups: int) : unit =
    emitJsStatement
        (frames, topups)
        """
      const a = window.__mininesAudio;
      console.log('[MiniNes audio] fps=' + $0 + ' topup/s=' + $1 +
                  ' buffered=' + (a ? a.buffered : -1) + ' underruns=' + (a ? a.underruns : -1));
    """
