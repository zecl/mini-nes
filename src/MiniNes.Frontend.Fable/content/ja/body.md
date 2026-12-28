<h1>MiniNes</h1>
<div class="tag">F# → JS (Fable) · 第8部ブラウザ出口</div>
<canvas id="screen" width="256" height="240"></canvas>
<div class="actions">
<input type="file" id="rom" accept=".nes" />
<label for="rom" class="btn"><svg class="btn__icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3v10"/><path d="M8 9l4 4 4-4"/><path d="M4 16v3a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-3"/></svg><span class="btn__label">ROM を開く (.nes)</span></label>
<button type="button" id="save" class="btn"><svg class="btn__icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 3h11l3 3v15H5z"/><path d="M8 3v5h7V3"/><path d="M8 13h8v8H8z"/></svg><span class="btn__label">セーブ</span></button>
<button type="button" id="load" class="btn"><svg class="btn__icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M3.5 12a8.5 8.5 0 1 0 2.6-6.1"/><path d="M3 4v5h5"/></svg><span class="btn__label">ロード</span></button>
</div>
<div id="status"></div>
<div class="keys">
<kbd>←</kbd><kbd>↑</kbd><kbd>↓</kbd><kbd>→</kbd> 十字
· <kbd>X</kbd> A · <kbd>Z</kbd> B · <kbd>Enter</kbd> Start · 右 <kbd>Shift</kbd> Select<br />
<kbd>Shift</kbd>+<kbd>S</kbd> セーブ · <kbd>Shift</kbd>+<kbd>L</kbd> ロード（localStorage・1 枠）<br />
音はクリックまたはキー操作のあと鳴り始めます
</div>
<div class="roms">
対応マッパーは <strong>0（NROM）</strong> と <strong>2（UxROM）</strong> のみ。<br />
例: Mapper&nbsp;0 — スーパーマリオブラザーズ / ドンキーコング<br />
例: Mapper&nbsp;2 — ロックマン / 悪魔城ドラキュラ / 魂斗羅<br />
（iNES ヘッダのマッパー番号が 0 または 2 か確認。市販 ROM は同梱しません）
</div>
<div class="notice">
教材なので、速さより読みやすさを優先しています。どのゲームも、ギリギリ動くくらいの速さです。<br />
MiniNes は個人による非公式のプロジェクトで、任天堂および各ゲームの権利者とは関係ありません。市販ゲームの ROM は配布していません。
</div>
