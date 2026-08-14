# fsdocs-tips — 教材フェンスの焼き込み

教材の `fsharp` フェンスを FSharp.Formatting で焼いて JSON に出す。サイト側（remark）は差し込むだけ。

`tools/fsformatting-probe` は測るためのツールで、こちらはサイトに入るものを作る。

## 使い方

原稿は mini-nes の中に無い。呼ぶ側が `--book` と `--out` を渡す。

```bash
dotnet run --project tools/fsdocs-tips -c Release -- \
  --book /path/to/content/projects/mini-nes/ja \
  --book /path/to/content/projects/mini-nes/en \
  --out  .fsdocs-tips/tips.json
```

サイト側のリポジトリからの呼び出し:

```powershell
dotnet run --project vendor/mini-nes/tools/fsdocs-tips -c Release -- `
  --book content/projects/mini-nes/ja `
  --book content/projects/mini-nes/en `
  --out  vendor/mini-nes/.fsdocs-tips/tips.json
```

章を絞るときは `--out` のあとに章ディレクトリ名を置く。`--sample` は 1 フェンスだけ HTML を出す。

## 加工の順序

```
前置きを捨てる → 切る → FormatHtml → id 付け替え（内容ハッシュ）→ 行に割る → JSON
```

`id` の付け替えは切るより後に置く。切る前の中身でハッシュを取ると、同じ id で中身が違う tip が
生まれる。切る処理自体は spans の段階で行う（HTML を文字列で切るとタグの途中で切れるため）。

## キー

フェンスのキーは章と本文から取る。remark 側も同じ計算で引く。

`fingerprint` は出力を変えうる入力を全部覆う。

```
切り方の版（TruncationVersion）/ 上限行数 / ハッシュ桁数
FSharp.Formatting の版 / 前置き / 参照 DLL 名 / MiniNes.dll の中身のハッシュ
```

入力を増やすときは `Main.fs` の `fingerprint` に足す。足さないと黙って古い型が出る。

## 踏んだ境界

`FsUnit` / `xunit` を PackageReference しない理由は `tools/fsformatting-probe/README.md`。
テスト参照のフェンスは型が付かないまま出る。
