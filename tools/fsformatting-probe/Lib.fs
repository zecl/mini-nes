/// 教材の fsharp フェンスを全数型チェックして測る。測るだけでサイトには何も入れない。
module Probe

open System
open System.Diagnostics
open System.IO
open System.Reflection
open System.Text
open System.Text.RegularExpressions
open FSharp.Formatting.CodeFormat

// ---- フェンスの取り出し ----

type Fence =
    { File: string // docs/book/ja からの相対パス
      Chapter: string // 章ディレクトリ（00-overview など）
      StartLine: int // ```fsharp の行番号（1 始まり）
      Code: string }

/// 数え方は `grep -rho '^```fsharp' docs/book/ja/ | wc -l` に合わせる。
/// 開きが ```fsharp で始まる行を数えるので、属性付き（```fsharp title=...）も含む。
let extractFences (bookRoot: string) =
    let files =
        Directory.GetFiles(bookRoot, "*.md", SearchOption.AllDirectories) |> Array.sort

    [ for file in files do
          let rel = Path.GetRelativePath(bookRoot, file).Replace('\\', '/')

          let chapter =
              match rel.Split('/') with
              | [| _ |] -> "(root)" // README.md など 章に属さないもの
              | parts -> parts[0]

          let lines = File.ReadAllLines(file)
          let mutable i = 0

          while i < lines.Length do
              if lines[i].StartsWith("```fsharp") then
                  let start = i
                  let body = ResizeArray<string>()
                  i <- i + 1
                  // 閉じは ``` で始まる行。開きの ```fsharp は既に消費している
                  while i < lines.Length && not (lines[i].StartsWith("```")) do
                      body.Add(lines[i])
                      i <- i + 1
                  // 閉じが見つからないままファイル末尾に来ることもある。その場合も 1 個として数える
                  if i < lines.Length then
                      i <- i + 1

                  yield
                      { File = rel
                        Chapter = chapter
                        StartLine = start + 1
                        Code = String.Join("\n", body) }
              else
                  i <- i + 1 ]

// ---- open の自動前置 ----

/// MiniNes の namespace 6 つを前置する。前置きの内容は条件そのものなので、
/// 数字を引くときは条件名と一緒に扱うこと
let openPrelude =
    [ "open MiniNes"
      "open MiniNes.Cpu"
      "open MiniNes.Ppu"
      "open MiniNes.Apu"
      "open MiniNes.Mapper"
      "open MiniNes.Input" ]

/// 深い open。`open MiniNes` はモジュール止まりで、モジュールの中に定義された型には届かない。
/// 型名と実体がずれているのではない。
let deepOpens =
    [ "open MiniNes.Machine"
      "open MiniNes.Cartridge"
      "open MiniNes.Bus"
      // `type SaveState` は `module SaveStateDto` の中に在る
      "open MiniNes.SaveStateDto" ]

/// 前置きを最大まで厚くしたときの open 行を DLL から作る。手で並べないので
/// 教材のモジュールが増えても追随する。天井の判定に使う
let maximalOpens (dllPath: string) =
    let asm = Assembly.LoadFrom(dllPath)

    let names =
        [ for t in asm.GetTypes() do
              // F# の module はリフレクション上 abstract sealed（static class）として現れる
              if t.IsAbstract && t.IsSealed && not t.IsNested && not (isNull t.FullName) then
                  yield t.FullName.Replace('+', '.')
              // 型が属している namespace も拾う
              if not (isNull t.Namespace) then
                  yield t.Namespace ]
        |> List.filter (fun n -> n.StartsWith("MiniNes"))
        |> List.distinct
        |> List.sort

    names |> List.map (fun n -> "open " + n)

/// 章が主に使う namespace を前置きの最後へ回す。F# の曖昧化は後に書いた open が勝つ。
let chapterNamespace (chapter: string) =
    match chapter with
    | "02-cpu" -> Some "MiniNes.Cpu"
    | "03-ppu" -> Some "MiniNes.Ppu"
    | "04-mapper" -> Some "MiniNes.Mapper"
    | "05-play" -> Some "MiniNes.Input"
    | "06-apu" -> Some "MiniNes.Apu"
    | "07-savestate" -> Some "MiniNes.SaveStateDto"
    | _ -> None

/// 章の namespace の open を末尾へ移す。行数は変えないので、順序だけの比較になる
let reorderForChapter (chapter: string) (prelude: string list) =
    match chapterNamespace chapter with
    | Some ns ->
        let line = "open " + ns

        if List.contains line prelude then
            (prelude |> List.filter (fun l -> l <> line)) @ [ line ]
        else
            prelude
    | None -> prelude

/// `namespace X` / `module X.Y`（`=` の無い宣言形）はファイルの先頭でなければならない。
/// その前に open を置くと、測りたいものとは別のエラーをこちらで作ってしまうので、後ろに差す
let private declHead =
    Regex(@"^\s*(namespace\s+\S+|module\s+[\w.`]+\s*)$", RegexOptions.Compiled)

/// 前置き後のソース / 足した行の開始インデックス / 足した行数 / 入れ方 を返す。
/// 開始インデックスが要るのは、前置した open 行を数から外すため。
/// 外さないと付与率が押し上がる。
let applyOpens (prelude: string list) (code: string) =
    let lines = code.Replace("\r\n", "\n").Split('\n') |> Array.toList

    let firstSignificant =
        lines
        |> List.tryFindIndex (fun l ->
            let t = l.Trim()
            t <> "" && not (t.StartsWith("//")))

    match firstSignificant with
    | Some idx when declHead.IsMatch(lines[idx]) ->
        let before = lines |> List.truncate (idx + 1)
        let after = lines |> List.skip (idx + 1)
        String.Join("\n", before @ prelude @ after), idx + 1, prelude.Length, "after-decl"
    | _ -> String.Join("\n", prelude @ lines), 0, prelude.Length, "prepend"

// ---- エラーの分類 ----

/// 分類はエラーメッセージの文字列で行うので UI カルチャに依存する。日英どちらの型も持つ。
/// 当たらなかったものは捨てず Other に落とし、実メッセージをそのまま出す
type ErrClass =
    | A_ChapterLocalType of string // 章の途中で定義される型（DLL に無い）
    | B_ModuleInnerType of string // DLL には在るがモジュールの内側（open だけでは届かない）
    | C_TestRef of string // FsUnit / Xunit
    | D_Fragment // インデントされた断片（構文エラー）
    | F_Ambiguous of string // 前置きを厚くした結果の曖昧化
    | Other of string

/// f（曖昧化）は a とは対策が逆を向く。a は open を足す側、f は open を絞る側。
/// F# 自身が「オープン ステートメントの順序を変更してください」と言うので、
/// 並べ替えが効く根拠になっている
let private ambiguous =
    Regex(
        @"(複数の型の一致|あいまいな参照|オープン ステートメントの順序|Multiple types were found|is ambiguous|ambiguous reference|order of your open)",
        RegexOptions.Compiled
    )

/// 「'X' が定義されていません」から X を取る。引用符は日英共通なので拾える
let private notDefined =
    Regex(@"['‘’](?<name>[^'‘’]+)['‘’].*(が定義されていません|is not defined)", RegexOptions.Compiled)

let private notDefinedEn =
    Regex(@"(is not defined|could not be found).*['‘’](?<name>[^'‘’]+)['‘’]", RegexOptions.Compiled)

/// 断片を抜き出したフェンスで出る構文エラー
let private syntaxErr =
    Regex(@"(予期しない|Unexpected|Incomplete structured construct)", RegexOptions.Compiled)

let private testRef =
    Regex(@"\b(FsUnit|Xunit|xUnit|NUnit)\b", RegexOptions.Compiled)

/// MiniNes.dll に在る名前の集合。a と b を分けるのに使う
let buildKnownNames (dllPath: string) =
    let asm = Assembly.LoadFrom(dllPath)
    let names = Collections.Generic.HashSet<string>(StringComparer.Ordinal)

    for t in asm.GetTypes() do
        // `Foo`1` のようなジェネリックの飾りを落とす
        let clean =
            let n = t.Name in

            (if n.Contains('`') then
                 n.Substring(0, n.IndexOf('`'))
             else
                 n)

        names.Add(clean) |> ignore

        if not (String.IsNullOrEmpty t.FullName) then
            names.Add(t.FullName) |> ignore
        // 入れ子（モジュールの内側の型）も拾う。これが b の判定材料になる
        for nt in t.GetNestedTypes(BindingFlags.Public ||| BindingFlags.NonPublic) do
            let cn =
                let n = nt.Name in

                (if n.Contains('`') then
                     n.Substring(0, n.IndexOf('`'))
                 else
                     n)

            names.Add(cn) |> ignore

    names

/// namespace 直下に在る名前 ＝ open だけで届くもの。b を a と分けるために、
/// 「DLL に在る」だけでなく「open で届くか」まで見る
let buildTopLevelNames (dllPath: string) =
    let asm = Assembly.LoadFrom(dllPath)
    let names = Collections.Generic.HashSet<string>(StringComparer.Ordinal)

    let opened =
        set
            [ "MiniNes"
              "MiniNes.Cpu"
              "MiniNes.Ppu"
              "MiniNes.Apu"
              "MiniNes.Mapper"
              "MiniNes.Input" ]

    // module を除く。module はリフレクション上 abstract sealed として現れ、これを
    // 「open で届く型」に数えると誤判定する。
    let isModule (t: Type) = t.IsAbstract && t.IsSealed

    for t in asm.GetTypes() do
        let ns = if isNull t.Namespace then "" else t.Namespace

        if opened.Contains(ns) && not t.IsNested && not (isModule t) then
            let clean =
                let n = t.Name in

                (if n.Contains('`') then
                     n.Substring(0, n.IndexOf('`'))
                 else
                     n)

            names.Add(clean) |> ignore

    names

let classify
    (known: Collections.Generic.HashSet<string>)
    (topLevel: Collections.Generic.HashSet<string>)
    (msg: string)
    =
    // f を先に見る。曖昧化の本文にも型名が出るので、後段の「が定義されていません」判定より
    // 前に置かないと a / b に紛れる
    if ambiguous.IsMatch(msg) then
        F_Ambiguous msg
    elif testRef.IsMatch(msg) then
        C_TestRef msg
    elif syntaxErr.IsMatch(msg) then
        D_Fragment
    else
        let m = notDefined.Match(msg)
        let m = if m.Success then m else notDefinedEn.Match(msg)

        if m.Success then
            let name = m.Groups["name"].Value

            let leaf =
                let i = name.LastIndexOf('.') in (if i >= 0 then name.Substring(i + 1) else name)

            if topLevel.Contains(leaf) then
                // open で届くはずなのに出ている。別の理由なので Other に落とす
                Other msg
            elif known.Contains(leaf) then
                B_ModuleInnerType leaf // DLL には在るが open では届かない
            else
                A_ChapterLocalType leaf // DLL に無い ＝ 章の途中で作る型
        else
            Other msg

// ---------------------------------------------------------------------------
// ---- 1 フェンスを測る ----
// ---------------------------------------------------------------------------

type FenceResult =
    { Fence: Fence
      PrependMode: string
      Errors: string list
      TotalTokens: int
      TippedTokens: int
      // 前置きの分。本文ではないので、混入量を出すためだけに持つ
      PreludeTokens: int
      PreludeTipped: int
      ElapsedMs: float }

/// Token を数える。Error の中にも Token が入っているので再帰する
let rec private countTokens (spans: TokenSpans) =
    let mutable total = 0
    let mutable tipped = 0

    for span in spans do
        match span with
        | TokenSpan.Token(_, _, tip) ->
            total <- total + 1

            if Option.isSome tip then
                tipped <- tipped + 1
        | TokenSpan.Error(_, _, body) ->
            let t, p = countTokens body
            total <- total + t
            tipped <- tipped + p
        | TokenSpan.Omitted _
        | TokenSpan.Output _ -> ()

    total, tipped

let measureFence (prelude: string list) (options: string) (fence: Fence) =
    let source, insertedAt, insertedCount, mode = applyOpens prelude fence.Code
    let sw = Stopwatch.StartNew()
    let errorSink = ResizeArray<string>()

    let snippets, sourceErrors =
        try
            CodeFormatter.ParseAndCheckSource("snippet.fsx", source, Some options, None, (fun e -> errorSink.Add(e)))
        with ex ->
            errorSink.Add($"[EXCEPTION] {ex.GetType().Name}: {ex.Message}")
            [||], [||]

    sw.Stop()

    let mutable total = 0
    let mutable tipped = 0
    // 前置きの分も別に数える。どれだけ混ざっていたかを出すため
    let mutable preludeTotal = 0
    let mutable preludeTipped = 0
    let mutable lineIdx = 0

    for Snippet(_, lines) in snippets do
        for Line(_, spans) in lines do
            let t, p = countTokens spans
            // 前置した open の行は数に入れない。本文に無い行なので、入れると付与率が押し上がる
            if lineIdx >= insertedAt && lineIdx < insertedAt + insertedCount then
                preludeTotal <- preludeTotal + t
                preludeTipped <- preludeTipped + p
            else
                total <- total + t
                tipped <- tipped + p

            lineIdx <- lineIdx + 1

    let errs =
        [ for SourceError(_, _, _, message) in sourceErrors -> message ]
        @ List.ofSeq errorSink

    { Fence = fence
      PrependMode = mode
      Errors = errs
      TotalTokens = total
      TippedTokens = tipped
      PreludeTokens = preludeTotal
      PreludeTipped = preludeTipped
      ElapsedMs = sw.Elapsed.TotalMilliseconds }

// ---------------------------------------------------------------------------
// ---- 入口 ----
// ---------------------------------------------------------------------------

let repoRoot () =
    // bin/Debug/net10.0 から 4 つ上が tools/fsformatting-probe、さらに 2 つ上がリポジトリ根
    let asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)
    Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", ".."))

/// c（FsUnit / Xunit）の測定に使う DLL をテストのビルド出力から拾う。
/// このプロジェクトで PackageReference しない理由は Probe.fsproj の末尾に書いてある。
/// 見つからなければ空を返す。呼び出し側は「測れなかった」と正直に出すこと。
/// `extra` は参照の連鎖を 1 段深くするためのもの。
let findTestRefsWith (root: string) (extra: string list) =
    let wanted =
        [ "FsUnit"; "FsUnit.Xunit"; "xunit.assert"; "xunit.core"; "xunit.abstractions" ]
        @ extra

    // 見るのは mini-nes の tests 側。参照先を間違えると測定ごと外れるので、
    // どちらを使ったかは出力に必ず出す
    let candidates =
        [ Path.Combine(root, "tests", "MiniNes.Tests", "bin", "Debug", "net10.0")
          Path.Combine(root, "tests", "MiniNes.Tests", "bin", "Release", "net10.0") ]

    match candidates |> List.tryFind Directory.Exists with
    | None -> [], "tests/MiniNes.Tests がビルドされていません"
    | Some dir ->
        let found =
            wanted
            |> List.map (fun n -> Path.Combine(dir, n + ".dll"))
            |> List.filter File.Exists

        let missing =
            wanted
            |> List.filter (fun n -> not (File.Exists(Path.Combine(dir, n + ".dll"))))

        let note =
            if missing.IsEmpty then
                dir
            else
                dir + "（見つからなかったもの: " + String.Join(", ", missing) + "）"

        found, note

let findTestRefs (root: string) = findTestRefsWith root []

// ---------------------------------------------------------------------------
// ---- ツールチップの中身 ----
// ---------------------------------------------------------------------------

/// ToolTipSpans を素のテキストにする。何行入るかが判断材料なので改行は残す
let rec tipToString (spans: ToolTipSpans) =
    spans
    |> List.map (fun s ->
        match s with
        | Literal text -> text
        | Emphasis inner -> tipToString inner
        | HardLineBreak -> "\n")
    |> String.concat ""

/// フェンス 1 個から (トークン本文, ツールチップ本文) を全部取り出す
let collectTips (prelude: string list) (options: string) (code: string) =
    let source, _, _, _ = applyOpens prelude code

    let snippets, _ =
        CodeFormatter.ParseAndCheckSource("snippet.fsx", source, Some options, None, ignore)

    let acc = ResizeArray<string * string>()

    let rec walk (spans: TokenSpans) =
        for span in spans do
            match span with
            | TokenSpan.Token(_, body, Some tip) -> acc.Add(body, tipToString tip)
            | TokenSpan.Token _ -> ()
            | TokenSpan.Error(_, _, inner) -> walk inner
            | TokenSpan.Omitted _
            | TokenSpan.Output _ -> ()

    for Snippet(_, lines) in snippets do
        for Line(_, spans) in lines do
            walk spans

    List.ofSeq acc

// ---------------------------------------------------------------------------
// ---- ツールチップを切る ----

/// 上限の既定値。5 行だと BusState が途中で切れるので選べない。
[<Literal>]
let DefaultTipMaxLines = 10

/// ツールチップを上限行数で切る。低レベルの道具で、実際に使うのは `truncateTipByOrigin`。
/// 切ったことが必ず分かる形で返す。黙って途中で終わらせると、列挙の 1 個目だけ見えて
/// 「この型はこう」と誤解される。返り値は (表示するテキスト, 切ったか)
let truncateTip (maxLines: int) (tip: string) =
    let lines = tip.Replace("\r\n", "\n").Split('\n')

    if lines.Length <= maxLines then
        tip, false
    else
        let rest = lines.Length - maxLines
        let kept = lines |> Array.truncate maxLines |> String.concat "\n"
        kept + $"\n… 他 {rest} 行", true

// ---------------------------------------------------------------------------
// ---- 教材が定義している型 ----
// ---------------------------------------------------------------------------

/// MiniNes.dll が定義しているレコード型と判別共用体の名前を集める。
/// 教材の型の最大行数が分かれば上限を一度で決められる。1 個ずつ対応すると繰り返しになる
let bookTypeNames (dllPath: string) =
    let asm = Assembly.LoadFrom(dllPath)

    [ for t in asm.GetTypes() do
          let name =
              let n = t.Name in

              (if n.Contains('`') then
                   n.Substring(0, n.IndexOf('`'))
               else
                   n)

          // F# のレコードと判別共用体だけ。モジュールや関数の入れ物は除く
          if FSharp.Reflection.FSharpType.IsRecord(t, BindingFlags.Public ||| BindingFlags.NonPublic) then
              yield name, "record"
          elif FSharp.Reflection.FSharpType.IsUnion(t, BindingFlags.Public ||| BindingFlags.NonPublic) then
              yield name, "union" ]
    |> List.distinctBy fst


/// 判定その 1。ツールチップ本文に .NET / FSharp.Core の出自が現れるか。
let isFrameworkTip (tip: string) =
    tip.Contains("System.")
    || tip.Contains("Microsoft.FSharp.")
    || tip.Contains("namespace System")
    || tip.Contains("名前空間 System")

/// `--------------------` の数 ＝ 候補の列挙数。F# のツールチップは候補をこれで区切る
let separatorCount (tip: string) =
    tip.Split([| "--------------------" |], StringSplitOptions.None).Length - 1

/// 判定その 2。列挙かどうかで見る。教材側の区切り数は最大 1 なので、
/// 2 以上で切れば教材側は 1 件も入らない。
let isEnumerationTip (tip: string) = separatorCount tip >= 2

/// 「切ってよいと判定できたものだけ切る」向きにしてある。判定漏れが切らない側に出るので、
/// 漏れても長いまま出るだけで済む。逆向きにすると教材側が切られる。
let truncateTipByOrigin (maxLines: int) (tip: string) =
    if isFrameworkTip tip || isEnumerationTip tip then
        truncateTip maxLines tip
    else
        tip, false
