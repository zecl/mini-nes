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
