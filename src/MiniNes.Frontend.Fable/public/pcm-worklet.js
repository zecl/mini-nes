// NES PCM を音声スレッドでストリーム再生する AudioWorkletProcessor。
// main スレッドから port.postMessage(Float32Array) で届いた samples を
// リングバッファに貯め、process() で音声レートに pop する。
// （Vite の public/ ゆえ dist 直下にコピーされ addModule から参照できる）
//
// ★クッション制御（buffering / playing の 2 状態）:
// リング空スタートのまま即 consume すると、供給（rAF 毎 ~735 samples）と消費
// （44.1kHz 連続）がレースしてバッファが常時 0 付近をうろつき、128-sample の
// 無音穴が頻発する＝「ブーブー」チョップ雑音（SMB 聴感ゲートで実際に発症）。
// native OpenAL 版で同型の穴を解決した実績の worklet 翻訳:
//   - buffering: 無音を出しつつ HIGH まで貯める（warmup prefill＝空スタート回避）
//   - playing:   pop して再生。枯渇（count=0）で buffering へ戻る
//   - 2 閾値（枯渇 0 / 再開 HIGH）のバンド＝単一閾値の枯渇↔再開 thrash を防ぐ
//   - 閾値判定は実リング充填 count 基準（「未再生分」だけを測る）
//   - resume（autoplay 解除）はこの状態機械に一切触らない（main 側も同様）
class PcmProcessor extends AudioWorkletProcessor {
  constructor() {
    super();
    // 約 1 秒分（sampleRate は AudioWorkletGlobalScope のグローバル）。
    // 満杯時は新規サンプルを捨てる＝レイテンシが 1 秒を超えて伸びない方を優先。
    this.ring = new Float32Array(sampleRate);
    this.readIdx = 0;
    this.writeIdx = 0;
    this.count = 0;
    // クッション: HIGH（~93ms）貯まるまで再生を始めない。rAF ジッタ（1-2 フレーム
    // 遅延=~735-1470 samples）を吸える深さ。深いほど途切れに強くレイテンシ増。
    this.playing = false;
    this.HIGH = 4096;
    // main へ実リング充填を報告する間引きカウンタ（8 quanta ≈ 23ms ごと）。
    // main はこの報告値が目標未満の rAF で NES を 1 フレーム追い足しする（Audio.fs 側）。
    this.tick = 0;
    // ★短時間枯渇のホールド: 枯渇の瞬間に無音へ落とすと数 ms の不足でも毎回クリック/
    // ギャップになる（ぷちぷちの正体）。直前サンプル値を保持して埋めれば数 ms の不足は
    // 聴感上ほぼ消える。持続枯渇（HOLD_MAX ≈ 185ms＝タブ非表示等の実停止）だけ
    // buffering へ落として貯め直す。
    this.last = 0;
    this.hold = 0;
    this.HOLD_MAX = 8192;
    this.port.onmessage = (e) => {
      const s = e.data;
      for (let i = 0; i < s.length; i++) {
        if (this.count < this.ring.length) {
          this.ring[this.writeIdx] = s[i];
          this.writeIdx = (this.writeIdx + 1) % this.ring.length;
          this.count++;
        }
      }
    };
  }
  process(inputs, outputs) {
    const out = outputs[0][0]; // mono
    if (!this.playing) {
      if (this.count >= this.HIGH) {
        this.playing = true; // クッションが貯まった＝再生開始
      } else {
        out.fill(0); // prefill 中は無音
        return true;
      }
    }
    for (let i = 0; i < out.length; i++) {
      if (this.count > 0) {
        this.last = this.ring[this.readIdx];
        out[i] = this.last;
        this.readIdx = (this.readIdx + 1) % this.ring.length;
        this.count--;
        this.hold = 0;
      } else if (this.hold < this.HOLD_MAX) {
        // 短時間枯渇: 直前サンプルをホールド（無音ギャップ/クリックを出さない）。
        out[i] = this.last;
        this.hold++;
      } else {
        // 持続枯渇（実停止）: 残りを無音で埋め、buffering へ戻って HIGH まで貯め直す。
        out.fill(0, i);
        this.playing = false;
        this.hold = 0;
        this.port.postMessage({ t: "u" }); // 診断: main が console.warn でカウント
        break;
      }
    }
    this.tick++;
    if (this.tick % 8 === 0) {
      this.port.postMessage({ t: "c", v: this.count }); // 実充填の定期報告
    }
    return true;
  }
}
registerProcessor("pcm-processor", PcmProcessor);
