# MiniNes — 教材用の最小 NES エミュレータ

NES 自作ハンズオン教材「第0-1部（Hello, World! MVP）」の成果物。空プロジェクトから写経して積み上げる教材コードで、既存 `../src/FsNes.Core`を**模範解答**として参照し「その章で必要な最小版」だけを書き起こしている。

第1部の到達点は **`hello.nes` を実行して画面に "HELLO, WORLD!" を描く**こと。

## 構成

```
tutorial/
  MiniNes.slnx                    ソリューション
  src/MiniNes/
    Cpu.fs                        6502 CPU（レジスタ・RAM・命令 step）
    Cartridge.fs                  iNES/NROM パース
    Ppu.fs                        PPU 最小（レジスタ・背景描画）
    Machine.fs                    CPU+PPU+Cart 結線・loadRom・savePng
  tests/MiniNes.Tests/            xUnit + FsUnit（CPU/Cartridge/PPU/Machine）
  roms/                           Hello World 自作 ROM（asm+cfg+chr+nes・ビルド手順は roms/README.md）
  run-minines.fsx                 MiniNes を走らせて Hello World を PNG 出力する最小ランナー
```

各章の到達点は **章末タグ**で checkout できる：

```bash
git checkout ch1-1   # 1-1 CPU 骨格の時点
git checkout ch1-5   # 1-5 結線して Hello World 到達（第1部ゴール）
```

## テストで動作確認する

```bash
cd tutorial
dotnet test          # 16 テスト緑（"hello.nes → nametable に 'H'" 等）
```

## Hello, World! を画面（PNG）に出す

MiniNes は entry point を持たない**ライブラリ**なので、`run-minines.fsx` で `loadRom → runUntilForever → savePng` を呼んで実行する：

```bash
cd tutorial
dotnet build src/MiniNes
dotnet fsi run-minines.fsx
```

→ `tutorial/minines-hello.png` に "HELLO, WORLD!" が出力される。

> `run-minines.fsx` はパスをスクリプト自身の場所（`tutorial/`）基準の相対指定にしている（`#r` と、`__SOURCE_DIRECTORY__` で anchor した ROM／出力パス）。どのカレントディレクトリから実行しても、リポジトリを別の場所へ置いても動く。事前に `dotnet build src/MiniNes` だけ必要。

スクリプトのエッセンス（実ファイルは冒頭に `#r "src/MiniNes/…/MiniNes.dll"` が付き、パスは `__SOURCE_DIRECTORY__` 基準。下は API の流れだけを示したもので、これが第1部 1-5「結線して Hello, World!」で読者が組み立てる API そのもの）：

```fsharp
open MiniNes.Machine
open System.IO
let m = loadRom (File.ReadAllBytes "roms/hello.nes")
runUntilForever m 100000   // forever ループ到達まで最大 10 万命令 step
savePng m "minines-hello.png"
```

## スコープと注意

- 出力は**黒背景＋白文字**。第1部 MVP は**色を省略**している（属性テーブルは単一パレット固定・色は第2部以降）。仕様どおり。
- MiniNes は現時点で「Hello, World! が出る」ところまで。**遊べるエミュ**（CPU 全命令・PPU 本格化・コントローラ入力・APU 音声）は第2部以降で育てる。
- 解説記事は `../docs/book/ja/` にある（読む順は `../docs/book/ja/README.md`）。

## 遊ぶ（第5部・MiniNes.Frontend）

```bash
dotnet run -c Release --project src/MiniNes.Frontend -- <ROMファイル.nes>
```

| キー | ボタン |
|---|---|
| X | A |
| Z | B |
| 右Shift | Select |
| Enter | Start |
| 矢印 | 十字キー |
| Esc | 終了 |

対応マッパーは **NROM(0) と UxROM(2) のみ**（MMC1/MMC3 などは未対応）。ROM は各自で用意する（市販 ROM は同梱していない）。

| マッパー | 動くタイトルの例 |
|---|---|
| **0** NROM | スーパーマリオブラザーズ、ドンキーコング、アイスクライマー、バルーンファイト |
| **2** UxROM | ロックマン、悪魔城ドラキュラ、魂斗羅、ダックテイルズ、メタルギア |

iNES ヘッダのマッパー番号が 0 または 2 か確認してから開くと安心です。
