; NES Hello, World!（NROM / mapper 0）
; リセット後に vblank を待ち、パレットとネームテーブルに "HELLO, WORLD!" を書いて
; 背景を表示し無限ループに入る。第1部のゴール ROM。
;
; CHR は roms/gen-chr.fsx が font8x8_basic から生成した hello.chr を .incbin する。
; タイル番号 = ASCII コードの規約（gen-chr.fsx 参照）ゆえ、message は ASCII 文字列を
; そのままネームテーブルのタイル番号として書ける。

; iNES ヘッダ（NROM, PRG 32KB, CHR 8KB, 横ミラー）
; ★リンカ設定 hello.cfg の PRG 領域は size=$8000（32KB）ゆえ、ヘッダの PRG 個数も
;   $02（16KB×2＝32KB）に合わせる。ここを $01（16KB）にすると CHR オフセットと
;   リセットベクタをエミュレータが誤読して真っ黒になる（NROM-256）。
.segment "HEADER"
  .byte "NES", $1A
  .byte $02          ; PRG 16KB x2 = 32KB
  .byte $01          ; CHR 8KB x1
  .byte $00, $00     ; mapper 0, 横ミラー

.segment "CODE"
reset:
  sei
  cld
  ldx #$40
  stx $4017          ; APU フレーム IRQ 無効
  ldx #$ff
  txs                ; スタック初期化
  inx                ; X=0
  stx $2000          ; NMI 無効
  stx $2001          ; 表示 OFF
  stx $4010          ; DMC IRQ 無効

: bit $2002          ; 1回目の vblank 待ち
  bpl :-
  ; RAM クリアは最小版では省略（教材で説明）
: bit $2002          ; 2回目の vblank 待ち（PPU ウォームアップ）
  bpl :-

  ; パレット書き込み（$3F00）
  lda $2002          ; PPUSTATUS 読みでアドレスラッチをリセット
  lda #$3f
  sta $2006
  lda #$00
  sta $2006
  ldx #$00
palette_loop:
  lda palette, x
  sta $2007
  inx
  cpx #$20
  bne palette_loop

  ; ネームテーブル $2000 の中央付近に "HELLO, WORLD!" を書く
  lda #$20
  sta $2006
  lda #$8a           ; 概ね画面上部のタイル位置
  sta $2006
  ldx #$00
text_loop:
  lda message, x
  beq done_text      ; 0 終端
  sta $2007
  inx
  jmp text_loop
done_text:

  ; スクロールを (0,0) にリセットする。
  ; ★$2006 への書き込みは PPU 内部のスクロールレジスタも動かすため、ここで $2005 を
  ;   2回書いて戻さないと画面がスクロールした状態で表示される（NES 定番の嵌まりどころ）。
  lda $2002          ; 書き込みトグル(w)を 0 に戻す
  lda #$00
  sta $2005          ; X スクロール = 0
  sta $2005          ; Y スクロール = 0

  ; 表示 ON（背景有効）
  lda #$1e
  sta $2001

forever:
  jmp forever

; NMI/IRQ は最小版では未使用
nmi:
irq:
  rti

palette:
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30

message:
  .byte "HELLO, WORLD!", $00

.segment "VECTORS"
  .word nmi, reset, irq

.segment "CHARS"
  ; ASCII タイル。gen-chr.fsx が font8x8_basic から生成（タイル番号 = ASCII）。
  .incbin "hello.chr"
