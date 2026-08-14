# fsformatting-probe

`FSharp.Formatting` を教材の `fsharp` フェンス全数に当てて、エラーの内訳とツールチップの
付与率を測る探針。**測るだけで、サイトには何も入れない。**焼く側は `tools/fsdocs-tips/`。

`Lib.fs` は `tools/fsdocs-tips/Tips.fsproj` から `Compile Include` で共有されている。
コピーではないので、触ったら両方のビルドを通すこと。

## 使い方

```bash
# c（FsUnit / Xunit）の測定に使う DLL の出どころ。先に要る
dotnet build tutorial/tests/MiniNes.Tests -c Debug

dotnet run --project tools/fsformatting-probe -c Debug

# 前置きの量を増やして頭打ちを見る
dotnet run --project tools/fsformatting-probe -c Debug -- --stage2
```

## 出るもの

標準出力と、このディレクトリに生成される `REPORT.md` / `REPORT-stage2.md`。

**レポートは追跡していない。**測るたびに書き換わるものなので、リポジトリに残すと
いつの条件で測った数字か分からない台帳になる。

## 測っているもの

| | 内容 |
|---|---|
| ① | エラーの内訳（a / b / c / d / f / その他） |
| ② | ツールチップ付与率（章別） |
| ③ | 同一プロセスで回したときの実測時間 |
| ④ | c が参照を足すと消えるか |
| ⑤ | b がどの章にどれだけ在るか |
| ⑥ | ツールチップの中身の実物 |

4 条件で測る。**数字を引くときは条件名と実行時点を必ず添えること。**

| 条件 | 参照 |
|---|---|
| 条件1 | `MiniNes` 参照 + `open` 前置 |
| 条件2 | 条件1 + FsUnit / Xunit 参照 |
| 条件3 | 条件2 + NHamcrest 参照 |
| 条件4 | 条件3 + 深い `open` |

## エラーの分類

| | 内容 | 対策の向き |
|---|---|---|
| a | 章の途中で定義される型（DLL に無い） | `open` を足しても解決しない |
| b | DLL には在るがモジュールの内側 | 深い `open` で届く |
| c | FsUnit / Xunit | 参照を足す |
| d | 断片を抜き出したフェンスの構文エラー | 原稿側 |
| f | 曖昧化 | `open` を絞る・並べ替える |
| その他 | 上に当たらなかったもの | 実メッセージをそのまま出す |

f だけは a と対策が逆を向く。その他は全件出し、上位 N 件で切らない。

## 触る前に読むもの

