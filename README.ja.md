# MiniNes

[English](README.md)

F# で書いた、小さな NES（ファミコン）エミュレータです。ハンズオンシリーズ **[F# で作る NES エミュレータ](https://zecl.dev/projects/mini-nes/)** の完成コードも、このリポジトリにあります。

空のプロジェクトから写経しながら作っていき、最後には、画面が出て、遊べて、音も鳴るようになります。デスクトップでもブラウザでも動きます。

- **記事を読む**: [日本語](https://zecl.dev/projects/mini-nes/) / [English](https://zecl.dev/en/projects/mini-nes/)
- **ブラウザで試す**: [デモ](https://zecl.dev/projects/mini-nes/play/)

[![build-and-test](https://github.com/zecl/mini-nes/actions/workflows/build-and-test.yml/badge.svg)](https://github.com/zecl/mini-nes/actions/workflows/build-and-test.yml)

## 必要なもの

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/)（ブラウザ版を動かすときだけ。CI は 24）
- [cc65](https://cc65.github.io/)（デモ ROM を自分でビルドするときだけ。ビルド済みのものは同梱）

```bash
git clone https://github.com/zecl/mini-nes.git
cd mini-nes
```

## 記事ごとのタグで答え合わせする

コードを書く記事ごとに、`ch1-1` から `ch8-2` までのタグを付けてあります。詰まったら、その記事を書き終えた時点のコードを確認できます。

```bash
git checkout ch6-3    # 6-3「DMC と本物の採点」を書き終えた時点
git checkout main     # 最新に戻す
```

| 章 | タグ | 記事 |
| --- | --- | --- |
| 1 Hello, World! | `ch1-1` 〜 `ch1-5` | CPU 骨格 / 最小命令 / iNES・NROM / PPU 最小 / 配線 |
| 2 CPU | `ch2-1` 〜 `ch2-8` | 構造化 / アドレッシング / ロード・ストア・転送 / 演算 / シフト / 分岐 / スタック・割込 / nestest |
| 3 PPU | `ch3-1` 〜 `ch3-8` | 骨格とタイミング / NMI / loopy / 背景描画 / パレット・ミラー / OAM / sprite 0 hit / blargg |
| 4 マッパー | `ch4-1` 〜 `ch4-4` | 抽象化 / UxROM / 特性化 / デモ ROM |
| 5 遊ぶ | `ch5-1` 〜 `ch5-4` | コントローラ / 入力デモ ROM / 画面に映す / 遊ぶ |
| 6 音（APU） | `ch6-1` 〜 `ch6-4` | フレームカウンタと Pulse / Triangle と Noise / DMC と apu_test / OpenAL |
| 7 どこでもセーブ | `ch7-1` `ch7-2` | スナップショット / Frontend 組み込み |
| 8 ブラウザ（Fable） | `ch8-1` `ch8-2` | ブラウザで遊ぶ / ブラウザでも続きから |

## Hello, World! を PNG に出す

MiniNes の本体はライブラリで、単体では起動できないので、小さなスクリプトから動かします。

```bash
dotnet build src/MiniNes
dotnet fsi run-minines.fsx
```

"HELLO, WORLD!" と書かれた `minines-hello.png` が出力されます。

## デスクトップで遊ぶ

```bash
dotnet run -c Release --project src/MiniNes.Frontend -- <ROMファイル.nes>
```

手元にゲームがなければ、`roms/input-demo.nes` をどうぞ。押したボタンが画面に出ます。

| キー | ボタン |
| --- | --- |
| X | A |
| Z | B |
| 右 Shift | Select |
| Enter | Start |
| 矢印 | 十字キー |
| F5 / F9 | セーブ / ロード（保存先は、Windows なら `%LocalAppData%/minines/saves/`） |
| Esc | 終了 |

## ブラウザで遊ぶ

```bash
dotnet tool restore                  # リポジトリのルートで一度だけ（Fable がインストールされる）
cd src/MiniNes.Frontend.Fable
npm install
npm run dev                          # http://localhost:5173/
```

**Shift+S** でセーブ、**Shift+L** でロードです（保存先は localStorage で、ROM 名ごとに 1 つ）。`npm run build` で、公開用のファイルが `dist/`（日本語）と `dist-en/`（英語）に出力されます。

## テストを実行する

```bash
dotnet test
```

第三者のテスト ROM（nestest・blargg）は同梱していません。**入れていない場合、それを使うテストは中身を実行しないまま「合格」と表示されます。** 結果が緑でも、全部のテストを実行したとは限りません。用意する方法は [`roms/README.md`](roms/README.md) に書いてあります。CI では毎回ダウンロードしています。

## 対応しているもの

- マッパー: **NROM(0) と UxROM(2) のみ**。ROM を開く前に、iNES ヘッダのマッパー番号を確認してください。
- PPU: blargg のテストから選んだものに合格しています。対象外にしたものとその理由は、記事に書いてあります。
- 市販ゲームの ROM は同梱していません。`roms/` にあるのは自作の ROM だけです。

速くて正確な、実用のコアを探しているなら [FsNes.Core](https://github.com/zecl/FsNes.Core) をどうぞ。この教材の出発点になったコアです。

## 構成

```
MiniNes.slnx                  ソリューション
src/MiniNes/                  エミュレータ本体（ライブラリ）
  Cpu/                        6502 CPU（命令表・アドレッシング・実行・割込）
  Ppu/                        PPU（レジスタ・背景・スプライト・タイミング）
  Apu/                        APU（Pulse×2・Triangle・Noise・DMC）
  Mapper/                     UxROM と、マッパーの振り分け
  Input/                      コントローラ
  Cartridge.fs Bus.fs Machine.fs   カセット / バス / 配線
  SaveState.fs SaveStateDto.fs     どこでもセーブ
src/MiniNes.Frontend/         デスクトップ版（Silk.NET・OpenAL）
src/MiniNes.Frontend.Fable/   ブラウザ版（Fable・canvas・Web Audio）
tests/MiniNes.Tests/          xUnit + FsUnit
roms/                         自作 ROM とそのソース
run-minines.fsx               Hello, World! を PNG に出す
run-input-demo.fsx            入力デモ ROM を画面なしで確認する
run-uxrom-demo.fsx            UxROM のデモを画面なしで確認する
render-wav.fsx                APU の出力を WAV に書き出す
check-openal.fsx              OpenAL が使えるか確認する
```

## ライセンス

[MIT](LICENSE)

MiniNes は個人による非公式のプロジェクトで、任天堂および各ゲームの権利者とは関係ありません。市販ゲームの ROM は配布していません。
