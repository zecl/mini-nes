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

## 第三者のテスト ROM は同梱していません

`nestest` と blargg のテスト ROM は、**再配布してよいという明確な根拠を確認できなかったため、
このリポジトリには置いていません。** 使うときは各自でダウンロードしてください。

置き場所が揃っていれば、テストはそのまま緑になります。**置いていない場合、その ROM を使う
テストは黙ってスキップします**（失敗にはなりません）。

すべて [christopherpow/nes-test-roms](https://github.com/christopherpow/nes-test-roms) から取れます。

```bash
git clone --depth 1 https://github.com/christopherpow/nes-test-roms.git /tmp/nes-test-roms
```

### nestest（第2部 CPU 検証用）

6502 CPU の定番検証 ROM と、その実行ログ（golden trace）。第2部で MiniNes の CPU を
公式命令の範囲で 1 行ずつ突合し、バイト一致を機械検証するために使います。作者は Kevin Horton。

```bash
cp /tmp/nes-test-roms/other/nestest.nes roms/
cp /tmp/nes-test-roms/other/nestest.log roms/
```

### blargg PPU テスト（第3部 PPU 検証用・`ppu/` 配下）

第3部（ch3-8）の受け入れゲート。MiniNes が「範囲 A（スキャンライン粒度＋命令境界サイクル・
NMI レース補正なし）で正当に PASS する」ことを実測確認した 14 本だけを使います。作者は Shay Green（blargg）。

```bash
cd /tmp/nes-test-roms
cp blargg_ppu_tests_2005.09.15b/{palette_ram,vram_access,sprite_ram}.nes    <mini-nes>/roms/ppu/
cp ppu_vbl_nmi/rom_singles/{01-vbl_basics,04-nmi_control,09-even_odd_frames}.nes <mini-nes>/roms/ppu/
cp sprite_hit_tests_2005.10.05/{01.basics,02.alignment,03.corners,04.flip}.nes   <mini-nes>/roms/ppu/
cp sprite_hit_tests_2005.10.05/{05.left_clip,06.right_edge,08.double_height,11.edge_timing}.nes <mini-nes>/roms/ppu/
```

範囲外（ドット単位の hit タイミング等で範囲 A では通せない）は使いません ——
sprite_hit `07.screen_bottom` / `09.timing_basics` / `10.timing_order` ほか。

### blargg APU テスト（第6部 APU 検証用・`apu/` 配下）

第6部（ch6-3）の受け入れゲート。blargg の apu_test（$6000 テキストプロトコル）8 本で、
実測どおり **8 本すべて PASS** します（MiniNes は APU を命令の縫い目でまとめて進めますが、
内部で 1 サイクルずつ tick するため APU サイクル精度を保ち、jitter / len_timing /
irq_flag_timing も通ります）。作者は Shay Green（blargg）。

```bash
cp /tmp/nes-test-roms/apu_test/rom_singles/*.nes <mini-nes>/roms/apu/
```

`1-len_ctr` / `2-len_table` / `3-irq_flag` / `4-jitter` / `5-len_timing` /
`6-irq_flag_timing` / `7-dmc_basics` / `8-dmc_rates` の 8 本（すべて NROM / mapper 0）。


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
