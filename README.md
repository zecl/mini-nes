[![build-and-test](https://github.com/zecl/mini-nes/actions/workflows/build-and-test.yml/badge.svg)](https://github.com/zecl/mini-nes/actions/workflows/build-and-test.yml)

# MiniNes — F# で作る NES エミュレータ（教材用リポジトリ）

ハンズオンシリーズ **「F# で作る NES エミュレータ」** の完成コード置き場です。
空プロジェクトから写経して積み上げ、最終的に **画面が出て・遊べて・音が鳴る** ところまで到達します。

- 解説記事: https://zecl.dev/projects/mini-nes/
  
## 記事タグで答え合わせする

各記事の到達点に **`ch1-1` 〜 `ch8-2` のタグ**が打ってあります。詰まったらその記事の完成状態へ飛べます。

```bash
git checkout ch6-3    # 6-3「DMC と本物の採点」を書き終えた時点
git checkout main     # 最新へ戻る
```

| 章 | タグ | 記事 |
|---|---|---|
| 1 Hello, World! | `ch1-1` `ch1-2` `ch1-3` `ch1-4` `ch1-5` | CPU 骨格 / 最小命令 / iNES・NROM / PPU 最小 / 結線して Hello, World! |
| 2 CPU | `ch2-1` … `ch2-8` | 構造化 / 全アドレッシング / LD・ST・転送 / 演算 / シフト / 分岐 / スタック・割込 / nestest |
| 3 PPU | `ch3-1` … `ch3-8` | 骨格とタイミング / NMI / loopy / 背景描画 / パレット・ミラー / OAM / sprite 0 hit / blargg |
| 4 マッパー | `ch4-1` `ch4-2` `ch4-3` `ch4-4` | 抽象化 / UxROM / 特性化 / デモ ROM |
| 5 遊ぶ | `ch5-1` `ch5-2` `ch5-3` `ch5-4` | コントローラ / 入力デモ ROM / 画面に映す / 遊ぶ |
| 6 音（APU） | `ch6-1` `ch6-2` `ch6-3` `ch6-4` | フレームカウンタ＋Pulse / Triangle・Noise / DMC・apu_test / OpenAL |
| 7 どこでもセーブ | `ch7-1` `ch7-2` | スナップショット / Frontend 組み込み |
| 8 ブラウザ（Fable） | `ch8-1` `ch8-2` | ブラウザで遊ぶ / ブラウザでも続きから |

`git log --oneline` がそのまま記事の並びになっています。

## 構成

```
MiniNes.slnx                  ソリューション（MiniNes / MiniNes.Frontend / Tests）
src/MiniNes/                  エミュレータ本体（ライブラリ）
  Cpu/                        6502 CPU（命令表・アドレッシング・実行・割込）
  Ppu/                        PPU（レジスタ・背景・スプライト・タイミング）
  Apu/                        APU（Pulse×2・Triangle・Noise・DMC）
  Cartridge.fs Bus.fs Machine.fs  カセット / バス / 結線
  Mapper.fs                   NROM(0) と UxROM(2)
  SaveState.fs SaveStateDto.fs    どこでもセーブ
src/MiniNes.Frontend/         Silk.NET のデスクトップフロントエンド（60fps・OpenAL）
src/MiniNes.Frontend.Fable/   Fable(F#→JS) のブラウザフロントエンド（canvas・Web Audio）
tests/MiniNes.Tests/          xUnit + FsUnit（nestest / blargg / apu_test は ROM を入れたときだけ走る）
roms/                         自作 ROM のみ。第三者のテスト ROM は各自で入れる（roms/README.md）
run-minines.fsx               Hello World を PNG 出力する最小ランナー
run-input-demo.fsx            入力デモ ROM のヘッドレス検証
run-uxrom-demo.fsx            UxROM バンク切替デモのヘッドレス検証
render-wav.fsx                APU の出力を WAV に書き出す
check-openal.fsx              OpenAL が使えるかの確認
```

## テストで動作確認する

```bash
dotnet test          # 152 テスト緑
```

第三者のテスト ROM（nestest・blargg）を入れていない場合、それを使うテストは**黙ってスキップ**します。
件数は変わらないので、緑になっても検証が走ったとは限りません。入れ方は `roms/README.md`。

## Hello, World! を PNG に出す

MiniNes は entry point を持たない**ライブラリ**なので、`run-minines.fsx` で
`loadRom → runUntilForever → savePng` を呼んで実行します。

```bash
dotnet build src/MiniNes
dotnet fsi run-minines.fsx
```

→ `minines-hello.png` に "HELLO, WORLD!" が出力されます。

```fsharp
open MiniNes.Machine
open System.IO
let m = loadRom (File.ReadAllBytes "roms/hello.nes")
runUntilForever m 100000   // forever ループ到達まで最大 10 万命令 step
savePng m "minines-hello.png"
```

## 遊ぶ（デスクトップ）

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
| F5 / F9 | セーブ / ロード（`%LocalAppData%/minines/saves/`） |
| Esc | 終了 |

対応マッパーは **NROM(0) と UxROM(2) のみ**（MMC1/MMC3 などは未対応）。ROM は各自で用意してください（市販 ROM は同梱していません）。

| マッパー | 動くタイトルの例 |
|---|---|
| **0** NROM | スーパーマリオブラザーズ、ドンキーコング、アイスクライマー、バルーンファイト |
| **2** UxROM | ロックマン、悪魔城ドラキュラ、魂斗羅、ダックテイルズ、メタルギア |

iNES ヘッダのマッパー番号が 0 または 2 か確認してから開くと安心です。

## 遊ぶ（ブラウザ・Fable）

```bash
cd src/MiniNes.Frontend.Fable
npm i
npm run dev
# → http://localhost:5173/
```

操作: **Shift+S = セーブ / Shift+L = ロード**（localStorage・ROM 名ごと 1 枠）

## ブラウザデモ（Fable）

```bash
cd src/MiniNes.Frontend.Fable
npm install
npm run build
```

成果物は `dist/`。

## スコープと注意

- 対応マッパーは NROM(0) / UxROM(2) のみ。
- PPU は blargg の curated サブセットまで。範囲外は記事側で理由つきに残しています。
- ライセンスは `LICENSE` を参照。
- **第三者のテスト ROM（nestest・blargg）は同梱していません。** 再配布してよいという明確な根拠を
  確認できなかったためです。入れ方は `roms/README.md` に書いてあります。
