; NES コントローラ入力デモ。毎フレーム $4016 をポーリングし、
; 押下ボタンを NT の 8 マスに 'A B S T U D L R'（非押下は '.'）で表示する。
; パッド読みは「ストローブ 1→0 → $4016 を 8 回読み、LSR+ROR で 1 バイトに集約」の標準イディオム。
; 8 回の ROR で最初に読んだ A が bit0 に落ちる（bit0=A .. bit7=Right）。
;
; PRG 32KB（NROM）。CHR は hello.chr 流用（タイル番号 = ASCII）。

pad = $00              ; ゼロページ: 集約したボタンバイト

; iNES ヘッダ（NROM, PRG 16KB×2=32KB, CHR-ROM 8KB, 横ミラー, mapper 0）
.segment "HEADER"
  .byte "NES", $1A
  .byte $02            ; PRG 16KB x2
  .byte $01            ; CHR 8KB x1（CHR-ROM。★byte5 と .incbin の整合）
  .byte $00            ; byte6: mapper 0, 横ミラー
  .byte $00            ; byte7

.segment "CODE"
reset:
  sei
  cld
  ldx #$40
  stx $4017
  ldx #$ff
  txs
  inx
  stx $2000            ; NMI 無効
  stx $2001            ; 表示 OFF
  stx $4010

: bit $2002
  bpl :-
: bit $2002
  bpl :-

  ; パレット（$3F00）
  lda $2002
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

  lda #$1e
  sta $2001            ; 表示 ON

main_loop:
  ; vblank 待ち（NMI は使わずポーリング）
: bit $2002
  bpl :-

  ; パッド読み: ストローブ 1→0
  lda #$01
  sta $4016
  lda #$00
  sta $4016
  ; $4016 を 8 回読み、bit0 を pad に右詰め集約（A が bit0 に落ちる）
  ldx #$08
read_loop:
  lda $4016
  lsr a                ; bit0 → C
  ror pad              ; C → pad（8 回で A,B,Select,Start,Up,Down,Left,Right が bit0..7 に並ぶ）
  dex
  bne read_loop

  ; NT $208A からの 8 マスに押下状態を表示（vblank 中の $2006/$2007 書き）
  lda #$20
  sta $2006
  lda #$8a
  sta $2006
  ldx #$00
show_loop:
  lda pad
  and mask_table, x
  beq show_dot
  lda letter_table, x  ; 押下 → ボタン文字
  bne show_write       ; （文字は常に非 0 ゆえ常時分岐）
show_dot:
  lda #$2e             ; 非押下 → '.'
show_write:
  sta $2007
  inx
  cpx #$08
  bne show_loop

  ; スクロールをリセットしてループ
  lda $2002
  lda #$00
  sta $2005
  sta $2005
  jmp main_loop

nmi:
irq:
  rti

letter_table:
  .byte $41, $42, $53, $54, $55, $44, $4c, $52   ; 'A','B','S','T','U','D','L','R'
mask_table:
  .byte $01, $02, $04, $08, $10, $20, $40, $80   ; bit0=A .. bit7=Right

palette:
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30

.segment "VECTORS"
  .word nmi, reset, irq

.segment "CHARS"
  .incbin "hello.chr"
