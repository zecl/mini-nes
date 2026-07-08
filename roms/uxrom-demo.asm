; NES UxROM（mapper 2）バンク切替デモ。
; bank 0 と bank 1 の同一アドレス $8000 に別のタイル ID（'A'/'B'）を置き、
; reset で「bank0 選択→$8000 読み→NT へ / bank1 選択→$8000 読み→NT へ」を行う。
; 同一アドレスが選択バンクで別の値を返す＝バンク切替を 1 画面で証明する。
;
; PRG: bank0(可変窓 $8000) + bank1(固定窓 $C000・reset/ベクタ常駐)。
; CHR: UxROM の定番どおり CHR-RAM（iNES ヘッダ byte5=0）。タイル（hello.chr・タイル番号=ASCII）は
;      PRG 固定バンクに埋め込み、reset が $2006/$2007 で 8KB を CHR-RAM へ転送する
;      （実際の UxROM ゲームと同じ作法。CHR-ROM は無いので自分で書き込む）。

; iNES ヘッダ（UxROM, PRG 16KB×2=32KB, CHR-RAM, 横ミラー, mapper 2）
.segment "HEADER"
  .byte "NES", $1A
  .byte $02          ; PRG 16KB x2
  .byte $00          ; CHR 0 = CHR-RAM
  .byte $20          ; byte6: mapper 下位ニブル=2, 横ミラー
  .byte $00          ; byte7: mapper 上位=0 → mapper 2

; bank 0（可変窓 $8000-$BFFF）: 先頭に タイル ID 'A'=$41 を置く。
.segment "BANK0"
  .byte $41          ; $8000 = 'A'

; bank 1（固定窓 $C000-$FFFF）: reset コード。先頭に タイル ID 'B'=$42 を置く。
; ★$C000 は $8000 窓に bank1 を選択したときにも見える先頭バイト。
.segment "CODE"
tile_b:
  .byte $42          ; ($C000) = 'B'。bank1 を $8000 窓へ選択すると $8000 から読める。

reset:
  sei
  cld
  ldx #$40
  stx $4017
  ldx #$ff
  txs
  inx
  stx $2000          ; NMI 無効
  stx $2001          ; 表示 OFF
  stx $4010

: bit $2002
  bpl :-
: bit $2002
  bpl :-

  ; CHR-RAM へタイルを転送（PPU $0000 ← chr_data 8KB）。
  ; UxROM に CHR-ROM は無いので、PRG に置いたタイルを起動時に自分で書き込む。
  lda $2002          ; アドレスラッチをリセット
  lda #$00
  sta $2006
  sta $2006          ; PPU アドレス $0000（パターンテーブル先頭）
  lda #<chr_data
  sta $00            ; ZP $00/$01 = 転送元ポインタ（下位・上位）
  lda #>chr_data
  sta $01
  ldx #$20           ; 256 バイト × $20 ページ = 8KB
  ldy #$00
chr_loop:
  lda ($00),y
  sta $2007
  iny
  bne chr_loop
  inc $01
  dex
  bne chr_loop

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

  ; NT $2000 の 2 マスに、bank0/bank1 の $8000 由来タイルを書く。
  lda #$20
  sta $2006
  lda #$8a
  sta $2006

  ; bank 0 を選択 → $8000 = 'A' を NT へ。
  lda #$00
  sta $8000          ; UxROM バンク選択（bank 0）
  lda $8000          ; = 'A'（bank0 の先頭）
  sta $2007

  ; bank 1 を選択 → $8000 = 'B' を NT へ。
  lda #$01
  sta $8000          ; UxROM バンク選択（bank 1）
  lda $8000          ; = 'B'（bank1 の先頭＝$C000 と同じ内容）
  sta $2007

  ; スクロール(0,0)へ
  lda $2002
  lda #$00
  sta $2005
  sta $2005

  lda #$1e
  sta $2001          ; 表示 ON

forever:
  jmp forever

nmi:
irq:
  rti

palette:
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30
  .byte $0f,$30,$30,$30, $0f,$30,$30,$30

; CHR-RAM へ転送するタイルデータ（hello.chr・タイル番号 = ASCII）。固定バンク内に置く。
chr_data:
  .incbin "hello.chr"

.segment "VECTORS"
  .word nmi, reset, irq
