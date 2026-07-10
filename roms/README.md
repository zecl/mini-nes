# Hello World ROM（自作・同梱可）

著作権フリー（本教材オリジナル）。市販 ROM とは別物。第1部のゴール ROM。

- `hello.asm` — Hello, World! のソース（6502 アセンブリ・正典）
- `hello.cfg` — ca65/ld65 の NROM リンカ設定
- `gen-chr.fsx` — CHR（フォント）生成スクリプト
- `hello.chr` — `gen-chr.fsx` が生成した CHR（`hello.asm` が `.incbin` する）
- `hello.nes` — ビルド済み ROM（40976 バイト＝ヘッダ16 + PRG32768 + CHR8192）

`hello.nes` はビルド生成物だが、CI には cc65 が無いためテストの正典（fixture）として commit している。

## フォントの出典

CHR のグリフは [font8x8_basic](https://github.com/dhepper/font8x8)（Daniel Hepper・パブリックドメイン）由来。
96 文字ぶんを `gen-chr.fsx` の中に持っている。

**タイル配置の規約**: タイル番号 N の位置に ASCII コード N のグリフを置く（例: 0x48 番地に 'H'）。
そのため `hello.asm` は ASCII 文字列をそのままネームテーブルのタイル番号として書ける。

## ビルド

[cc65](https://cc65.github.io/) スイート（ca65 / ld65）が必要。
（Windows は公式スナップショット `cc65-snapshot-win32.zip` を展開して `bin/` を PATH に通す。）

```bash
# 1. CHR を生成（font8x8_basic → hello.chr）
dotnet fsi gen-chr.fsx

# 2. アセンブル → リンク
ca65 hello.asm -o hello.o
ld65 -C hello.cfg hello.o -o hello.nes
```

`hello.nes`（40976 バイト）が生成される。

## nestest（第2部 CPU 検証用・出典明記で同梱）

`nestest.nes` / `nestest.log` は 6502 CPU の定番検証 ROM とその実行ログ（golden trace）。
第2部で MiniNes の CPU を公式命令の範囲で 1 行ずつ突合し、バイト一致を機械検証するために使う。

- 作者: Kevin Horton（nestest）
- 出典: [christopherpow/nes-test-roms](https://github.com/christopherpow/nes-test-roms)（`other/nestest.nes` / `other/nestest.log`）
- テスト用途で広く再配布されている定番 ROM。本教材では読者が段階タグを checkout してそのまま
  テストを緑にできるよう、出典明記のうえ fixture として同梱する。

★注記（メンテナ向け）: 元のエミュレータは方針として第三者 ROM を commit せず CI で DL するが、
tutorial は写経体験を優先し同梱する（意図的な分岐）。tutorial を公開リポへ切り出す段階で、
再配布可否と出典表記を再確認する。

## blargg PPU テスト（第3部 PPU 検証用・`ppu/` 配下・出典明記で同梱）

`ppu/*.nes` は第3部（ch3-8）の受け入れゲート＝MiniNes で実際にパスさせる curated サブセット。
「範囲 A（スキャンライン粒度＋命令境界
サイクル・NMI レース補正無し）で正当に PASS する」ことを実測確認した 14 本のみを同梱する。

- 作者: Shay Green（blargg）
- 出典: [christopherpow/nes-test-roms](https://github.com/christopherpow/nes-test-roms)
  （`blargg_ppu_tests_2005.09.15b/` ・ `ppu_vbl_nmi/rom_singles/` ・ `sprite_hit_tests_2005.10.05/`）
- テスト用途で広く再配布されている定番 ROM。読者が段階タグ（ch3-8）を checkout してそのまま
  `dotnet test` を緑にできるよう、出典明記のうえ fixture として同梱する。

同梱 14 本（全て NROM / mapper 0）:
- `blargg_ppu_tests_2005`（画面 result code "$01" 判定）: `palette_ram.nes` / `vram_access.nes` / `sprite_ram.nes`
- `ppu_vbl_nmi`（$6000 プロトコル判定）: `01-vbl_basics.nes` / `04-nmi_control.nes` / `09-even_odd_frames.nes`
- `sprite_hit_tests`（画面 "PASSED" 判定）: `01.basics` / `02.alignment` / `03.corners` / `04.flip` /
  `05.left_clip` / `06.right_edge` / `08.double_height` / `11.edge_timing`

範囲外（ドット単位 hit タイミング等で範囲 A では通せない）は**同梱しない**（gap 一覧は上記 acceptance ノート参照）:
sprite_hit `07.screen_bottom` / `09.timing_basics` / `10.timing_order` ほか。

## blargg APU テスト（第6部 APU 検証用・`apu/` 配下・出典明記で同梱）

`apu/*.nes` は第6部（ch6-3）の受け入れゲート＝blargg の apu_test（$6000 テキストプロトコル）を
MiniNes で実際にパスさせる curated サブセット。実測で確認したとおり **8 本すべて PASS**（MiniNes は APU を命令の縫い目でまとめて進めるが、内部で
1 サイクルずつ tick するため APU サイクル精度を保ち、jitter / len_timing / irq_flag_timing も通る）
＝gap ゼロで 8 本すべて同梱する。

- 作者: Shay Green（blargg）
- 出典: [christopherpow/nes-test-roms](https://github.com/christopherpow/nes-test-roms)
  （`apu_test/rom_singles/` ・ blargg_apu_2005.07.30）
- テスト用途で広く再配布されている定番 ROM。読者が段階タグ（ch6-3）を checkout してそのまま
  `dotnet test` を緑にできるよう、出典明記のうえ fixture として同梱する。

同梱 8 本（全て NROM / mapper 0）:
- `1-len_ctr` / `2-len_table` / `3-irq_flag` / `4-jitter` / `5-len_timing` /
  `6-irq_flag_timing` / `7-dmc_basics` / `8-dmc_rates`

## UxROM バンク切替デモ ROM（第4部・自作・同梱可）

`uxrom-demo.nes` は UxROM（mapper 2）のバンク切替を 1 画面で証明する自作 ROM。
bank 0 と bank 1 の同一アドレス $8000 に別タイル（'A'/'B'）を置き、選択バンクを切り替えて
両方を画面に書く。CHR は UxROM の定番どおり **CHR-RAM**（ヘッダ CHR 0 個）で、タイル
（`hello.chr` を流用・タイル番号 = ASCII）は PRG 固定バンクに埋め込み、起動時に
$2006/$2007 で CHR-RAM へ転送する（実際の UxROM ゲームと同じ作法）。

### ビルド
```bash
ca65 uxrom-demo.asm -o uxrom-demo.o
ld65 -C uxrom-demo.cfg uxrom-demo.o -o uxrom-demo.nes
```

## コントローラ入力デモ ROM（第5部・自作・同梱可）

`input-demo.nes` は毎フレーム $4016 をポーリングし、押下ボタンを `A B S T U D L R`
（非押下は `.`）で画面に表示する自作 ROM。ストローブ 1→0 → 8 回シリアル読みの
標準イディオムを実 6502 コードで示す。CHR は `hello.chr` を流用（タイル番号 = ASCII）。

### ビルド
```bash
ca65 input-demo.asm -o input-demo.o
ld65 -C input-demo.cfg input-demo.o -o input-demo.nes
```
