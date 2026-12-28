<h1>MiniNes</h1>
<div class="tag">F# → JS (Fable) · Chapter 8 Browser Output</div>
<canvas id="screen" width="256" height="240"></canvas>
<div class="actions">
<input type="file" id="rom" accept=".nes" />
<label for="rom" class="btn"><svg class="btn__icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3v10"/><path d="M8 9l4 4 4-4"/><path d="M4 16v3a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-3"/></svg><span class="btn__label">Open ROM (.nes)</span></label>
<button type="button" id="save" class="btn"><svg class="btn__icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 3h11l3 3v15H5z"/><path d="M8 3v5h7V3"/><path d="M8 13h8v8H8z"/></svg><span class="btn__label">Save</span></button>
<button type="button" id="load" class="btn"><svg class="btn__icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M3.5 12a8.5 8.5 0 1 0 2.6-6.1"/><path d="M3 4v5h5"/></svg><span class="btn__label">Load</span></button>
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
<div class="notice">
This is teaching code, so it favors readability over speed. Every game runs, but only just.<br />
MiniNes is an unofficial personal project and is not affiliated with Nintendo or any game rights holders. No commercial game ROMs are distributed.
</div>
