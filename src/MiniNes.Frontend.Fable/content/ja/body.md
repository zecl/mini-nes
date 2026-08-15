<h1>MiniNes</h1>
<div class="tag">F# → JS (Fable) · 第8部ブラウザ出口</div>
<canvas id="screen" width="256" height="240"></canvas>
<div class="actions">
<input type="file" id="rom" accept=".nes" />
<label for="rom" class="btn">ROM を開く (.nes)</label>
<button type="button" id="save" class="btn">セーブ</button>
<button type="button" id="load" class="btn">ロード</button>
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
