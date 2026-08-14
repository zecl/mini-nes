module Main

open System
open System.Diagnostics
open System.IO
open System.Reflection
open System.Text
open Probe

[<EntryPoint>]
let main (argv: string[]) =
    Console.OutputEncoding <- Encoding.UTF8
    let root = repoRoot ()
    let bookRoot = Path.Combine(root, "docs", "book", "ja")
    let asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)

    // 参照先の DLL は自分の bin に並んだものを使う。パスを手で書かないことで
    // 「参照先が違う」を構造で避ける
    let dllOf name = Path.Combine(asmDir, name + ".dll")
    let miniNes = dllOf "MiniNes"

    if not (File.Exists miniNes) then
        eprintfn "MiniNes.dll がありません: %s" miniNes
        exit 1

    let fsharpCore = dllOf "FSharp.Core"

    let baseRefs = [ miniNes; fsharpCore ] |> List.filter File.Exists

    let testRefs, testRefNote = findTestRefs root

    let optsOf (refs: string list) =
        refs |> List.map (fun r -> $"-r:\"{r}\"") |> String.concat " "

    let fences = extractFences bookRoot
    printfn "フェンス数（```fsharp）: %d" (List.length fences)
    printfn "参照（条件1）: %s" (baseRefs |> List.map Path.GetFileName |> String.concat ", ")
    printfn "参照（条件2 = 条件1 + テスト）: %s" (testRefs |> List.map Path.GetFileName |> String.concat ", ")
    printfn "  テスト DLL の出どころ: %s" testRefNote

    if testRefs.IsEmpty then
        printfn "  条件2 は 測れません（DLL が 無い）。先に dotnet build tests/MiniNes.Tests を してください。"

    printfn ""

    let known = buildKnownNames miniNes
    let topLevel = buildTopLevelNames miniNes
    printfn "MiniNes.dll の名前: 全 %d / うち open で届く %d" known.Count topLevel.Count
    printfn ""

    // ---- 天井を見るための測り方 ----
    // 天井はエラー件数では測れない。f が増えても全体は良くなることがある。
    // 判定は tipped の差分で行う。
    if argv |> Array.contains "--stage2" then
        let opts3 =
            let t3, _ = findTestRefsWith root [ "NHamcrest" ]
            (baseRefs @ t3) |> List.map (fun r -> $"-r:\"{r}\"") |> String.concat " "

        let basePrelude = openPrelude @ deepOpens

        let runChapter (reorder: bool) (fs: Fence list) =
            fs
            |> List.map (fun f ->
                let p =
                    if reorder then
                        reorderForChapter f.Chapter basePrelude
                    else
                        basePrelude

                measureFence p opts3 f)

        // 順序を変えるだけなので、原稿にも行数にも触らない
        let firstChapter = "02-cpu"

        let target = fences |> List.filter (fun f -> f.Chapter = firstChapter)

        printfn "=== a-1（open の順序）… %s の %d フェンスで 1 回だけ 測る ===" firstChapter (List.length target)
        let before = runChapter false target
        let after = runChapter true target

        let sumTip (rs: FenceResult list) =
            rs |> List.sumBy (fun r -> r.TippedTokens)

        let sumTok (rs: FenceResult list) =
            rs |> List.sumBy (fun r -> r.TotalTokens)

        let countF (rs: FenceResult list) =
            rs
            |> List.sumBy (fun r ->
                r.Errors
                |> List.filter (fun m ->
                    match classify known topLevel m with
                    | F_Ambiguous _ -> true
                    | _ -> false)
                |> List.length)

        printfn ""
        printfn "```"
        printfn "%-28s %8s %8s %6s" "" "トークン" "tipped" "f"
        printfn "%-28s %8d %8d %6d" "前置きそのまま（Cpu → Ppu …）" (sumTok before) (sumTip before) (countF before)
        printfn "%-28s %8d %8d %6d" "章の namespace を最後へ" (sumTok after) (sumTip after) (countF after)
        printfn "%-28s %8s %+8d %+6d" "差" "" (sumTip after - sumTip before) (countF after - countF before)
        printfn "```"
        printfn ""

        // -------------------------------------------------------------------
        // 全章を、順序そのまま / 章の namespace を最後へ の 2 条件で通す
        // -------------------------------------------------------------------
        let sw = Stopwatch.StartNew()
        printfn "=== 全章 … 2 条件で 測定中（%d フェンス × 2） ===" (List.length fences)
        let allBefore = runChapter false fences
        let allAfter = runChapter true fences
        sw.Stop()
        printfn "  完了: %.1f 秒" sw.Elapsed.TotalSeconds

        let stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        let sb = StringBuilder()
        let out (s: string) = sb.AppendLine(s) |> ignore

        out "# 段2 … 章ごとの実測"
        out ""
        // 前置きの行数は表ごとに違う。ここに 1 つだけ書くと、どの表の条件かが消える
        out "条件: MiniNes + FsUnit/Xunit + NHamcrest 参照（前置きの行数は表ごとに見出しへ）"
        out $"実行時点: {stamp}（数字を引くときは条件名と実行時点を添えること）"
        out ""
        out "## a-1（open の順序）— 章の namespace を最後へ"
        out ""
        out "```"
        out (sprintf "%-14s %6s %8s %8s %8s %6s %6s" "章" "前置き" "tipped前" "tipped後" "差" "f前" "f後")

        let chapters = fences |> List.map (fun f -> f.Chapter) |> List.distinct |> List.sort

        for ch in chapters do
            let bs = allBefore |> List.filter (fun r -> r.Fence.Chapter = ch)
            let af = allAfter |> List.filter (fun r -> r.Fence.Chapter = ch)

            out (
                sprintf
                    "%-14s %6d %8d %8d %+8d %6d %6d"
                    ch
                    (List.length basePrelude)
                    (sumTip bs)
                    (sumTip af)
                    (sumTip af - sumTip bs)
                    (countF bs)
                    (countF af)
            )

        out (
            sprintf
                "%-14s %6s %8d %8d %+8d %6d %6d"
                "合計"
                ""
                (sumTip allBefore)
                (sumTip allAfter)
                (sumTip allAfter - sumTip allBefore)
                (countF allBefore)
                (countF allAfter)
        )

        out "```"
        out ""
        out "天井の判定はtipped の差分。f の件数ではない（f は原因の内訳）。"
        out ""

        let classOf (r: FenceResult) =
            r.Errors |> List.map (classify known topLevel)

        // 章ごとの内訳。採用条件は順序を直したほう
        let chapterTable (title: string) (rows: FenceResult list) =
            out title
            out ""
            out "```"

            out (
                sprintf
                    "%-14s %6s %8s %8s %6s %5s %4s %4s %4s %4s %4s %5s"
                    "章"
                    "フェンス"
                    "トークン"
                    "tipped"
                    "率"
                    "a"
                    "b"
                    "c"
                    "d"
                    "f"
                    "他"
                    "err0"
            )

            for ch in chapters do
                let rs = rows |> List.filter (fun r -> r.Fence.Chapter = ch)
                let cls = rs |> List.collect classOf

                let n p = cls |> List.filter p |> List.length

                let tok = sumTok rs
                let tip = sumTip rs

                out (
                    sprintf
                        "%-14s %6d %8d %8d %6.1f%% %5d %4d %4d %4d %4d %4d %5d"
                        ch
                        (List.length rs)
                        tok
                        tip
                        (if tok = 0 then 0.0 else 100.0 * float tip / float tok)
                        (n (function
                            | A_ChapterLocalType _ -> true
                            | _ -> false))
                        (n (function
                            | B_ModuleInnerType _ -> true
                            | _ -> false))
                        (n (function
                            | C_TestRef _ -> true
                            | _ -> false))
                        (n (function
                            | D_Fragment -> true
                            | _ -> false))
                        (n (function
                            | F_Ambiguous _ -> true
                            | _ -> false))
                        (n (function
                            | Other _ -> true
                            | _ -> false))
                        (rs |> List.filter (fun r -> r.Errors.IsEmpty) |> List.length)
                )

            out "```"
            out ""

        chapterTable "## 章ごとの内訳（a〜f ＋ その他）— 前置き 10 行" allAfter

        // その他は全件。上位 N 件で切らない
        let otherTable (label: string) (rows: FenceResult list) =
            let otherMsgs =
                rows
                |> List.collect classOf
                |> List.choose (function
                    | Other m -> Some m
                    | _ -> None)
                |> List.countBy id
                |> List.sortByDescending snd

            out $"## その他（全 {List.length otherMsgs} 種・{otherMsgs |> List.sumBy snd} 件・切っていない）— {label}"
            out ""
            out "```"
            otherMsgs |> List.iter (fun (m, n) -> out $"{n, 4} × {m}")
            out "```"
            out ""

        otherTable "前置き 10 行" allAfter

        // -------------------------------------------------------------------
        // 天井の本体。前置きの量を増やして tipped が増え続けるかを見る。順序の話とは別
        // -------------------------------------------------------------------
        let maximal = maximalOpens miniNes

        let ladder =
            [ "6 行（namespace だけ）", openPrelude
              "10 行（＋深い open）いまの前置き", basePrelude
              $"{List.length maximal} 行（DLL から 最大）", maximal ]

        out "## 天井 — 前置きの量を増やしたときの tipped"
        out ""
        out "```"
        out (sprintf "%-34s %8s %8s %8s %6s" "前置き" "トークン" "tipped" "差" "f")

        let mutable prevTip = -1
        // 最大の前置き（実際に焼いている条件）の結果を章ごとの内訳にも回す
        let mutable maximalRows: FenceResult list = []

        for label, p in ladder do
            // 順序は章の namespace を最後に揃えて、量だけを変える
            let rs =
                fences
                |> List.map (fun f -> measureFence (reorderForChapter f.Chapter p) opts3 f)

            if List.length p = List.length maximal then
                maximalRows <- rs

            let tip = sumTip rs

            out (
                sprintf
                    "%-34s %8d %8d %8s %6d"
                    label
                    (sumTok rs)
                    tip
                    (if prevTip < 0 then "-" else sprintf "%+d" (tip - prevTip))
                    (countF rs)
            )

            prevTip <- tip

        out "```"
        out ""
        out "天井 ＝「open を足したのに tipped が増えない／減る」。f の件数では判定しない。"
        out ""

        // 実際に焼いている条件でも章ごとに出す。上の表と混ぜて読むと
        // 「章が薄い」と「条件が違う」が見分けられない
        chapterTable $"## 章ごとの内訳（a〜f ＋ その他）— 前置き {List.length maximal} 行（焼いている条件）" maximalRows
        otherTable $"前置き {List.length maximal} 行（焼いている条件）" maximalRows

        let path = Path.Combine(root, "tools", "fsformatting-probe", "REPORT-stage2.md")
        File.WriteAllText(path, sb.ToString(), UTF8Encoding(false))
        printfn "%s" (sb.ToString())
        printfn "→ %s" (Path.GetRelativePath(root, path))
        exit 0

    let runAll label (prelude: string list) (options: string) =
        printfn "=== %s … 測定中（同一プロセス・エージェント再利用） ===" label
        let swAll = Stopwatch.StartNew()

        let results =
            fences
            |> List.mapi (fun i f ->
                let r = measureFence prelude options f

                if (i + 1) % 25 = 0 then
                    printfn "  %d / %d" (i + 1) (List.length fences)

                r)

        swAll.Stop()
        printfn "  完了: %.1f 秒" swAll.Elapsed.TotalSeconds
        printfn ""
        results, swAll.Elapsed.TotalSeconds

    let r1, t1 = runAll "条件1（MiniNes 参照 + open 前置）" openPrelude (optsOf baseRefs)

    let r2, t2 =
        runAll "条件2（条件1 + FsUnit / Xunit 参照）" openPrelude (optsOf (baseRefs @ testRefs))

    // 条件2 で c は消えたが NHamcrest のエラーが生えた。参照の連鎖が 1 段深いので、
    // 「c は参照を足せば消える」がどこまで本当かをここで見る
    let testRefs3, testRefNote3 = findTestRefsWith root [ "NHamcrest" ]
    printfn "参照（条件3 = 条件2 + NHamcrest）: %s" testRefNote3

    let r3, t3 =
        runAll "条件3（条件2 + NHamcrest 参照）" openPrelude (optsOf (baseRefs @ testRefs3))

    // 深い open を足すと Machine / Cartridge / SaveState が消えるかを測る。
    // 型名と実体がずれているのではなく、module の中に同名の型が在る
    let r4, t4 =
        runAll "条件4（条件3 + 深い open）" (openPrelude @ deepOpens) (optsOf (baseRefs @ testRefs3))

    // レポートを書く
    let sb = StringBuilder()

    let out (s: string) =
        printfn "%s" s
        sb.AppendLine(s) |> ignore

    let report label (results: FenceResult list) (totalSec: float) =
        out $"## {label}"
        out ""

        // ③ 時間
        let times = results |> List.map (fun r -> r.ElapsedMs)
        let first = List.head times
        let rest = List.tail times
        out "### 実測時間（同一プロセス）"
        out "```"
        out $"全 {List.length results} 個 合計       : {totalSec:F1} 秒"
        out $"1 個目（ウォームアップ）: {first:F0} ms"
        out $"2 個目以降の平均        : {(List.average rest):F0} ms"
        out $"2 個目以降の最大        : {(List.max rest):F0} ms"
        out "```"
        out ""

        // ① エラー内訳
        let classified =
            results
            |> List.collect (fun r -> r.Errors |> List.map (fun m -> r, classify known topLevel m, m))

        let countOf f =
            classified |> List.filter (fun (_, c, _) -> f c) |> List.length

        let a =
            countOf (function
                | A_ChapterLocalType _ -> true
                | _ -> false)

        let b =
            countOf (function
                | B_ModuleInnerType _ -> true
                | _ -> false)

        let c =
            countOf (function
                | C_TestRef _ -> true
                | _ -> false)

        let d =
            countOf (function
                | D_Fragment -> true
                | _ -> false)

        // f は a とは対策が逆を向くので分けて出す。同じ対策に落ちるものを分けても意味は無い
        let f =
            countOf (function
                | F_Ambiguous _ -> true
                | _ -> false)

        let others =
            classified
            |> List.filter (fun (_, cl, _) ->
                match cl with
                | Other _ -> true
                | _ -> false)

        let fencesWithErr =
            results |> List.filter (fun r -> not r.Errors.IsEmpty) |> List.length

        out "### ① エラー内訳（全数）"
        out "```"
        out $"エラーを含むフェンス : {fencesWithErr} / {List.length results}"
        out $"エラー総数           : {List.length classified}"
        out $"  a 章の途中で定義される型 : {a}"
        out $"  b モジュール内のローカル型: {b}"
        out $"  c テストの参照           : {c}"
        out $"  d インデントされた断片   : {d}"
        out $"  f 曖昧化（open を絞る側）: {f}"
        out $"  その他                 : {List.length others}"
        out "```"
        out ""


        if others.IsEmpty then
            out "その他が 0 件です。分類が 緩い可能性を 疑ってください（cto 指示）。"
        else
            // 全件出す。上位 N 件で切ると、切った外にあるものが誰にも見えないままになる
            let kinds =
                others
                |> List.map (fun (_, _, m) -> m)
                |> List.countBy id
                |> List.sortByDescending snd

            out $"#### その他の 実メッセージ（全 {List.length kinds} 種・件数つき・切っていない）"
            out "```"

            kinds |> List.iter (fun (m, n) -> out $"{n, 4} × {m}")

            out "```"

        out ""

        // ② ツールチップ付与率（章別）
        out "### ② ツールチップ付与率（章別）"
        out "```"
        out (sprintf "%-14s %6s %8s %8s %7s" "章" "フェンス" "トークン" "tipped" "率")

        results
        |> List.groupBy (fun r -> r.Fence.Chapter)
        |> List.sortBy fst
        |> List.iter (fun (ch, rs) ->
            let tot = rs |> List.sumBy (fun r -> r.TotalTokens)
            let tip = rs |> List.sumBy (fun r -> r.TippedTokens)
            let pct = if tot = 0 then 0.0 else float tip / float tot * 100.0
            out (sprintf "%-14s %6d %8d %8d %6.1f%%" ch (List.length rs) tot tip pct))

        let tot = results |> List.sumBy (fun r -> r.TotalTokens)
        let tip = results |> List.sumBy (fun r -> r.TippedTokens)
        out (sprintf "%-14s %6d %8d %8d %6.1f%%" "合計" (List.length results) tot tip (float tip / float tot * 100.0))
        out "```"
        out ""

        // 前置きの混入。上の数字から何を外したか。外さないと率が上がる
        let pTot = results |> List.sumBy (fun r -> r.PreludeTokens)
        let pTip = results |> List.sumBy (fun r -> r.PreludeTipped)
        out "上の数字からは 前置した open 6 行を 外してある（本文に 無い行なので）。"
        out "```"
        out $"外した分            : {pTot} トークン ／ うち tipped {pTip}"

        let naive = float (tip + pTip) / float (tot + pTot) * 100.0

        out $"外さずに 数えた場合 : {naive:F1}%%（実際は {(float tip / float tot * 100.0):F1}%%）"
        out "```"
        out ""

        // ⑤ b がどの章にどれだけ
        // 2 つ一緒に出す。片方だけでは深い open を足すコストが見えない
        let clean = results |> List.filter (fun r -> r.Errors.IsEmpty) |> List.length

        let dirtyButTipped =
            results |> List.filter (fun r -> not r.Errors.IsEmpty && r.TippedTokens > 0)

        out "### T3 の判断材料"
        out "```"
        out $"① エラー 0 の フェンス                    : {clean} / {List.length results}"
        out $"② エラーは あるが tipped が 1 個以上 ある : {List.length dirtyButTipped} / {List.length results}"
        out ""
        out "b 案（エラー 0 だけ FSharp.Formatting）を 採ると ②は expressive-code に 落ちる"
        out "  ＝ 型が 付いていたのに 捨てることになる フェンス"

        let lostTips = dirtyButTipped |> List.sumBy (fun r -> r.TippedTokens)
        let allTips = results |> List.sumBy (fun r -> r.TippedTokens)
        out $"  捨てる tipped トークン: {lostTips} / {allTips}（{float lostTips / float allTips * 100.0:F1}%%）"
        out "```"
        out ""

        out "### ⑤ b（モジュール内のローカル型）が どの章に どれだけ"
        out "```"

        classified
        |> List.choose (fun (r, cl, _) ->
            match cl with
            | B_ModuleInnerType n -> Some(r.Fence.Chapter, n)
            | _ -> None)
        |> List.groupBy fst
        |> List.sortByDescending (fun (_, xs) -> List.length xs)
        |> List.iter (fun (ch, xs) ->
            let names =
                xs
                |> List.map snd
                |> List.countBy id
                |> List.sortByDescending snd
                |> List.truncate 6

            let namesStr = names |> List.map (fun (n, c) -> $"{n}×{c}") |> String.concat " "
            out (sprintf "%-14s %4d 件   %s" ch (List.length xs) namesStr))

        out "```"
        out ""
        a, b, c, d, List.length others

    out "# フェーズ1 — 実測（全数）"
    out ""
    out $"- フェンス数: {List.length fences}"
    let preludeStr = openPrelude |> String.concat " / "
    out $"- 前置き: open {openPrelude.Length} 行（{preludeStr}）"

    let modesStr =
        r1
        |> List.countBy (fun r -> r.PrependMode)
        |> List.map (fun (m, n) -> m + "=" + string n)
        |> String.concat " / "

    out $"- 前置きの入れ方: {modesStr}"
    out ""

    let a1, b1, c1, d1, o1 = report "条件1（MiniNes 参照 + open 前置）" r1 t1
    let a2, b2, c2, d2, o2 = report "条件2（条件1 + FsUnit / Xunit 参照）" r2 t2
    let a3, b3, c3, d3, o3 = report "条件3（条件2 + NHamcrest 参照）" r3 t3
    let a4, b4, c4, d4, o4 = report "条件4（条件3 + 深い open）" r4 t4

    out "## ④ c（FsUnit / Xunit）は 参照を足すと 消えるか"
    out ""
    out "c だけを 見ると 消えます。ただし その他が どう動いたかを 一緒に 見ないと 嘘になる。"
    out ""
    out "```"
    out (sprintf "%-8s %6s %6s %6s %6s %8s %8s" "条件" "a" "b" "c" "d" "その他" "合計")

    let line (n: string) (a: int) (b: int) (c: int) (d: int) (o: int) =
        out (sprintf "%-8s %6d %6d %6d %6d %8d %8d" n a b c d o (a + b + c + d + o))

    line "条件1" a1 b1 c1 d1 o1
    line "条件2" a2 b2 c2 d2 o2
    line "条件3" a3 b3 c3 d3 o3
    line "条件4" a4 b4 c4 d4 o4
    out "```"

    // -----------------------------------------------------------------------
    // ツールチップの中身を長い型と短い型の両方について実物のまま出す。
    // 何行入るかが判断材料なので、要約せずそのまま並べる
    // -----------------------------------------------------------------------
    let opts3 = optsOf (baseRefs @ testRefs3)

    let tips =
        fences
        |> List.collect (fun f ->
            collectTips openPrelude opts3 f.Code
            |> List.map (fun (tok, tip) -> f.Chapter, tok, tip))
        |> List.distinctBy (fun (_, tok, tip) -> tok, tip)

    let lineCount (s: string) = s.Split('\n').Length


    /// ツールチップの 1 行目だけ取る。突き合わせの表示用
    let firstLine (s: string) = s.Split('\n')[0]
    out ""
    out "## フェーズ2 の判断材料 … ツールチップの中身"
    out ""
    out $"- ユニークな（トークン, ツールチップ）の組: {List.length tips}"

    let byLines =
        tips |> List.countBy (fun (_, _, tip) -> lineCount tip) |> List.sortBy fst

    out "- 行数の分布:"
    out "```"

    for n, c in byLines do
        out (sprintf "  %2d 行 : %5d 件" n c)

    out "```"
    out ""

    out "### 長いもの（上位 5・実物そのまま）"

    for ch, tok, tip in tips |> List.sortByDescending (fun (_, _, t) -> lineCount t) |> List.truncate 5 do
        out ""
        out $"**`{tok}`**（{ch} ／ {lineCount tip} 行）"
        out "```"
        out tip
        out "```"

    out ""
    out "### 短いもの（1 行のもの・先頭 8 件）"
    out "```"

    for _, tok, tip in tips |> List.filter (fun (_, _, t) -> lineCount t = 1) |> List.truncate 8 do
        out (sprintf "%-18s %s" tok tip)

    out "```"

    // 上限の判断に使う BusState をそのまま出す
    out ""
    out "### owner が 名指しした `BusState`"

    match
        tips
        |> List.filter (fun (_, tok, _) -> tok = "BusState")
        |> List.sortByDescending (fun (_, _, t) -> lineCount t)
        |> List.tryHead
    with
    | Some(ch, _, tip) ->
        out $"（{ch} ／ {lineCount tip} 行）"
        out "```"
        out tip
        out "```"
    | None -> out "見つかりませんでした（トークンとして tipped されていない）。"

    // -----------------------------------------------------------------------
    // 上限を一度で決めるための数字。1 個ずつ対応していると同じことが繰り返し起きるので、
    // 教材が定義しているレコードと判別共用体を全部出す
    // -----------------------------------------------------------------------
    let bookTypes = bookTypeNames miniNes |> Map.ofList

    let bookTypeTips =
        tips
        |> List.filter (fun (_, tok, _) -> bookTypes.ContainsKey tok)
        |> List.map (fun (_, tok, tip) -> tok, bookTypes[tok], lineCount tip)
        |> List.groupBy (fun (tok, kind, _) -> tok, kind)
        |> List.map (fun ((tok, kind), xs) -> tok, kind, xs |> List.map (fun (_, _, n) -> n) |> List.max)
        |> List.sortByDescending (fun (_, _, n) -> n)

    out ""
    out "## 教材が 定義している 型の ツールチップ行数"
    out ""
    out $"- MiniNes.dll が 定義する レコード / DU: {bookTypes.Count} 個"
    out $"- そのうち ツールチップに 現れたもの: {List.length bookTypeTips} 個"
    out "```"
    out (sprintf "%-20s %-8s %s" "型" "種類" "行数（最大）")

    for tok, kind, n in bookTypeTips do
        out (sprintf "%-20s %-8s %d" tok kind n)

    out "```"

    match bookTypeTips with
    | [] -> out "教材の型が 1 つも 現れませんでした。測り方を 疑ってください。"
    | (topName, _, topN) :: _ ->
        out ""
        out "```"
        out $"教材の型の 最大行数 : {topN} 行（{topName}）"
        out $"＝ 教材の型が 全部 入る 最小の 上限は {topN}"
        out $"{topN} > 20 なので 単一の上限では 決めない（出自で 分ける）"
        out "```"

    // -----------------------------------------------------------------------
    // 出自の判定を 1 本にしない。1 本だと誤判定に気づけないので、独立した 2 本の
    // 食い違いを出す。
    // -----------------------------------------------------------------------
    let byName (tok: string) = bookTypes.ContainsKey tok
    let byTipText (tip: string) = tip.Contains("MiniNes")

    let disagree =
        tips |> List.filter (fun (_, tok, tip) -> byName tok <> byTipText tip)

    out ""
    out "## ① 出自の 判定（2 本 立てて 突き合わせた）"
    out ""
    out "```"
    out $"判定A（型名が MiniNes の レコード/DU）  : {tips |> List.filter (fun (_, t, _) -> byName t) |> List.length} 件"
    out $"判定B（ツールチップ本文に MiniNes）      : {tips |> List.filter (fun (_, _, t) -> byTipText t) |> List.length} 件"
    out $"食い違い                              : {List.length disagree} 件"
    out "```"

    if not disagree.IsEmpty then
        out ""
        out "#### 食い違ったもの（上位 12）"
        out "```"

        for _, tok, tip in disagree |> List.truncate 12 do
            let a = if byName tok then "A○" else "A×"
            let b = if byTipText tip then "B○" else "B×"
            out (sprintf "%-22s %s %s   %s" tok a b (firstLine tip))

        out "```"

    out ""
    out "判定B は 問いが 違う … 名前空間トークン（`MiniNes` / `Cpu` …）まで 拾い、"
    out "`BusState`（定義本文に MiniNes の 文字が 出ない）を 落とす。判定A を 採る。"
    out ""

    // 判定A の弱点（同名の .NET 型との衝突）を自分で測って潰す
    let collisions =
        tips
        |> List.filter (fun (_, tok, tip) ->
            byName tok && (tip.Contains("System.") || tip.Contains("namespace System")))

    out "```"
    out $"判定A が 教材の型と 見たもの        : {tips |> List.filter (fun (_, t, _) -> byName t) |> List.length} 件"
    out $"うち ツールチップに System. を含む: {List.length collisions} 件（衝突候補）"
    out "```"

    // -----------------------------------------------------------------------
    // ---- ツールチップを切る ----
    // -----------------------------------------------------------------------
    out ""
    out $"## 切る処理（案3 … .NET / FSharp.Core と 判定できたものだけ 上限 {DefaultTipMaxLines} 行）"
    out ""

    let applied =
        tips
        |> List.map (fun (ch, tok, tip) -> ch, tok, truncateTipByOrigin DefaultTipMaxLines tip)

    let cut = applied |> List.filter (fun (_, _, (_, w)) -> w)

    // 教材側が混ざっていないかを名指しで見張る
    let bookTypeSet = bookTypeNames miniNes |> List.map fst |> Set.ofList

    // 見張りは 3 本立てる。DLL のレコードと判別共用体、ツールチップ本文の MiniNes、
    // そして過去に実際に漏れた 5 件の名指し。前 2 本が取りこぼしたら 3 本目に出る
    let knownLeaks =
        [ "PulseChannel"; "TriangleChannel"; "DmcChannel"; "Apu"; "GlRenderer" ]

    let origTipOf tok =
        tips
        |> List.filter (fun (_, t, _) -> t = tok)
        |> List.map (fun (_, _, tp) -> tp)
        |> List.tryHead
        |> Option.defaultValue ""

    let leaked =
        cut
        |> List.filter (fun (_, tok, _) ->
            bookTypeSet.Contains tok
            || (origTipOf tok).Contains("MiniNes")
            || List.contains tok knownLeaks)

    out "```"
    out $"ユニークな組            : {List.length tips}"
    out $"切ったもの              : {List.length cut}（{float (List.length cut) / float (List.length tips) * 100.0:F1}%%）"
    out $"教材側が 混ざった数  : {List.length leaked} 件"
    out "```"

    if not cut.IsEmpty then
        out ""
        out "### 切った 全件（何を 切っているか・毎回 全部 出す）"
        out "```"
        out (sprintf "%-24s %s" "トークン" "元の行数")

        for _, tok, _ in cut do
            let orig =
                tips
                |> List.filter (fun (_, t, _) -> t = tok)
                |> List.map (fun (_, _, tp) -> lineCount tp)
                |> List.max

            out (sprintf "%-24s %d 行" tok orig)

        out "```"

    // 陽性対照。逆向きだと教材側が切られることを見せる。
    // これが 0 件のままなら向きを変えた意味が無い
    let oldForm =
        tips
        |> List.filter (fun (_, tok, tip) -> not (bookTypeSet.Contains tok) && snd (truncateTip DefaultTipMaxLines tip))

    let oldFormBookSide =
        oldForm
        |> List.filter (fun (_, tok, _) ->
            [ "PulseChannel"; "TriangleChannel"; "DmcChannel"; "Apu"; "GlRenderer" ]
            |> List.contains tok)

    out ""
    out "陽性対照①（前の形 ＝ 向きが 逆 だと 教材側が 切られる）"
    out "```"
    out $"前の形（教材の レコード/DU 以外を 切る）で 切られる : {List.length oldForm} 件"
    out $"うち 教材側（PulseChannel 等）                    : {List.length oldFormBookSide} 件"
    out $"案3（.NET と 判定できたものだけ 切る）で 切られる    : {List.length cut} 件"
    out $"うち 教材側                                        : {List.length leaked} 件"
    out "```"

    let cutAt n =
        tips
        |> List.filter (fun (_, _, t) -> snd (truncateTipByOrigin n t))
        |> List.length

    // 判定の材料を実測する。長いツールチップは型が複雑なのではなく列挙なので、
    // 区切りの数で数えられる。分布を見る
    let sepCount (t: string) =
        (t.Split([| "--------------------" |], StringSplitOptions.None)).Length - 1

    out ""
    out "### 判定の材料 … 区切り（`--------------------`）の数"
    out ""
    out "```"
    out (sprintf "%-8s %8s %s" "区切り数" "件数" "うち 教材側")

    tips
    |> List.map (fun (_, tok, tip) -> sepCount tip, tok, tip)
    |> List.groupBy (fun (n, _, _) -> n)
    |> List.sortBy fst
    |> List.iter (fun (n, xs) ->
        let bookSide =
            xs
            |> List.filter (fun (_, tok, tip) ->
                bookTypeSet.Contains tok
                || tip.Contains("MiniNes")
                || List.contains tok knownLeaks)
            |> List.length

        out (sprintf "%-8d %8d %d" n (List.length xs) bookSide))

    out "```"
    out ""

    let bookMaxSep =
        tips
        |> List.filter (fun (_, tok, tip) ->
            bookTypeSet.Contains tok
            || tip.Contains("MiniNes")
            || List.contains tok knownLeaks)
        |> List.map (fun (_, _, tip) -> sepCount tip)
        |> fun xs -> if xs.IsEmpty then 0 else List.max xs

    out "```"
    out $"教材側の 区切り数の 最大 : {bookMaxSep}"

    let actionSep =
        tips
        |> List.filter (fun (_, t, _) -> t = "Action")
        |> List.map (fun (_, _, tp) -> sepCount tp)
        |> function
            | [] -> 0
            | xs -> List.max xs

    out $"Action の 区切り数         : {actionSep}"
    out "```"

    out ""
    out "陽性対照②（上限を 変えて 件数が 動くか）"
    out "```"

    for n in [ 1; 5; 10; 15; 500 ] do
        out (sprintf "  上限 %3d 行 → 切られる %4d 件" n (cutAt n))

    out "```"
    out ""

    let outPath = Path.Combine(root, "tools", "fsformatting-probe", "REPORT.md")
    File.WriteAllText(outPath, sb.ToString(), UTF8Encoding(false))
    printfn ""
    printfn "レポート: %s" outPath
    0
