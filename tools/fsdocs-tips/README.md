# fsdocs-tips — 教材フェンスの焼き込み

教材の `fsharp` フェンスを FSharp.Formatting で焼いて JSON に出す。サイト側（remark）は差し込むだけ。

`tools/fsformatting-probe` は測るためのツールで、こちらはサイトに入るものを作る。

## 使い方

```bash
# 教材の全章（既定）
dotnet run --project tools/fsdocs-tips -c Release

# 章を指定
dotnet run --project tools/fsdocs-tips -c Release -- 02-cpu 03-ppu

# 実物の形を見る（1 フェンスだけ HTML を出す）
dotnet run --project tools/fsdocs-tips -c Release -- --sample
```

出力は `docs/site/.fsdocs-tips/tips.json`。gitignore 済みでコミットしない。
`docs/site` の `prebuild` / `predev` から `scripts/fsdocs-tips.mjs` 経由で回る。

`FSDOCS_TIPS=off` で焼かない。JSON が無ければ remark は何もしないので `fsharp` は expressive-code の
ままになり、.NET が無い環境でもサイトは建つ。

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
