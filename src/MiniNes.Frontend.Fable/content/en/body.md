<h1>MiniNes</h1>
<div class="tag">F# → JS (Fable) · Part 8 Browser Output</div>
<canvas id="screen" width="256" height="240"></canvas>
<div class="actions">
<input type="file" id="rom" accept=".nes" />
<label for="rom" class="btn">Open ROM (.nes)</label>
<button type="button" id="save" class="btn">Save</button>
<button type="button" id="load" class="btn">Load</button>
</div>
<div id="status"></div>
<div class="keys">
<kbd>←</kbd><kbd>↑</kbd><kbd>↓</kbd><kbd>→</kbd> D-pad
· <kbd>X</kbd> A · <kbd>Z</kbd> B · <kbd>Enter</kbd> Start · Right <kbd>Shift</kbd> Select<br />
<kbd>Shift</kbd>+<kbd>S</kbd> Save · <kbd>Shift</kbd>+<kbd>L</kbd> Load (localStorage, 1 slot)<br />
Sound starts playing after a click or key press
</div>
<div class="roms">
The only supported mappers are <strong>0 (NROM)</strong> and <strong>2 (UxROM)</strong>.<br />
Example: Mapper&nbsp;0 — Super Mario Bros. / Donkey Kong<br />
Example: Mapper&nbsp;2 — Mega Man / Castlevania / Contra<br />
(Check whether the mapper number in the iNES header is 0 or 2. Commercial ROMs are not included)
</div>
