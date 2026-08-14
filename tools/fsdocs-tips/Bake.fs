/// 教材の `fsharp` フェンスを FSharp.Formatting で焼き、`docs/site/.fsdocs-tips/tips.json` に出す。
/// 生成物はコミットしない。
module Bake

open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions
open FSharp.Formatting.CodeFormat
open Probe

// ---------------------------------------------------------------------------
// キー
// ---------------------------------------------------------------------------

/// 切り方の版。`truncateTipByOrigin` を変えたらここを手で上げる。
/// 生成物の使い回しは、キーが出力を変えうる入力を全部覆っているときだけ正しい。
[<Literal>]
let TruncationVersion = "2026-08-08/origin-split(案3)"

let private sha256Hex (bytes: byte[]) =
    use sha = SHA256.Create()

    sha.ComputeHash(bytes)
    |> Array.map (fun b -> b.ToString("x2"))
    |> String.concat ""

let hashText (s: string) = sha256Hex (Encoding.UTF8.GetBytes s)

let hashFile (path: string) = sha256Hex (File.ReadAllBytes path)

/// キーに章を混ぜる。前置きが章ごとに違うため、本文だけのハッシュだと同じ本文の
/// フェンスが章を跨いで衝突し、別の章の前置きで焼いた結果が出る。出力は出るので気づけない。
let fenceKey (chapter: string) (code: string) = hashText (chapter + "\n" + code)

// ---------------------------------------------------------------------------
// 章ごとの前置き
// ---------------------------------------------------------------------------

/// 前置きはフェンス独立で、ページ内で累積させない。連結するとエラーは減るが、構文エラーで
/// 後続が丸ごと壊れてツールチップの総数は減る。章を跨いだ型は完成版 DLL の参照で補う。
let mutable maximalPrelude: string list = []

let preludeFor (chapter: string) =
    let p =
        if maximalPrelude.IsEmpty then
            openPrelude @ deepOpens
        else
            maximalPrelude

    reorderForChapter chapter p

// ---------------------------------------------------------------------------
// 切る
// ---------------------------------------------------------------------------

let private textToSpans (text: string) : ToolTipSpans =
    let parts = text.Replace("\r\n", "\n").Split('\n')

    [ for i in 0 .. parts.Length - 1 do
          if i > 0 then
              yield HardLineBreak

          yield Literal parts[i] ]

/// 切るのは FormatHtml の前（spans の段階）。HTML を文字列で切るとタグの途中で切れる。
/// 効いている制約は id の付け替えが切るより後であること。ハッシュは切った後の HTML から取る。
let truncateSpansTip (maxLines: int) (tip: ToolTipSpans) =
    let text = tipToString tip
    let cut, didCut = truncateTipByOrigin maxLines text
    if didCut then textToSpans cut else tip

let rec private truncateTokenSpans (maxLines: int) (spans: TokenSpans) : TokenSpans =
    spans
    |> List.map (fun span ->
        match span with
        | TokenSpan.Token(kind, body, Some tip) -> TokenSpan.Token(kind, body, Some(truncateSpansTip maxLines tip))
        | TokenSpan.Error(kind, message, body) -> TokenSpan.Error(kind, message, truncateTokenSpans maxLines body)
        | other -> other)

let truncateSnippets (maxLines: int) (snippets: Snippet[]) =
    snippets
    |> Array.map (fun (Snippet(title, lines)) ->
        Snippet(
            title,
            lines
            |> List.map (fun (Line(orig, spans)) -> Line(orig, truncateTokenSpans maxLines spans))
        ))

// ---------------------------------------------------------------------------
// 前置き行を捨てる
// ---------------------------------------------------------------------------

/// FormatHtml は型チェックしたソース全体の HTML を返すので、捨てないと本文に `open` が出て
/// 読者に見えるコードが原稿と変わる。捨てるのは snippets の段階（行が Line として分かれている）。
let dropPreludeLines (insertedAt: int) (insertedCount: int) (snippets: Snippet[]) =
    if insertedCount = 0 then
        snippets
    else
        snippets
        |> Array.map (fun (Snippet(title, lines)) ->
            let kept =
                lines
                |> List.indexed
                |> List.filter (fun (i, _) -> i < insertedAt || i >= insertedAt + insertedCount)
                |> List.map snd

            Snippet(title, kept))

// ---------------------------------------------------------------------------
// id の付け替え
// ---------------------------------------------------------------------------

/// `html.ToolTip` が返す塊から 1 個ずつの div を取り出す。
let private tipDivPattern =
    Regex(
        @"<div\s+popover[^>]*\bid=""(?<id>[^""]+)""[^>]*>(?<body>.*?)</div>",
        RegexOptions.Singleline ||| RegexOptions.Compiled
    )

type Tip = { Id: string; Html: string }

/// 切った後の中身のハッシュで付け替える。FormatHtml が畳むのは 1 回の呼び出しの中だけなので、
/// これでフェンスを跨いで同じ型を 1 個に畳める。桁は衝突しない幅を実測してから呼び出し側が渡す。
let reidTips (digits: int) (bodyHtml: string) (tooltipHtml: string) =
    let map = Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal)
    let tips = Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal)

    for m in tipDivPattern.Matches(tooltipHtml) do
        let oldId = m.Groups["id"].Value
        let inner = m.Groups["body"].Value
        let newId = "ft" + (hashText inner).Substring(0, digits)
        map[oldId] <- newId
        tips[newId] <- inner

    // 属性値として一致したものだけ差し替える（本文中の同じ文字列を巻き込まない）
    let replaced =
        Regex.Replace(
            bodyHtml,
            @"data-fsdocs-tip=""(?<id>[^""]+)""",
            fun m ->
                let id = m.Groups["id"].Value

                match map.TryGetValue id with
                | true, newId -> $"data-fsdocs-tip=\"{newId}\""
                | _ -> m.Value
        )

    replaced, tips

// ---------------------------------------------------------------------------
// 1 フェンスを焼く
// ---------------------------------------------------------------------------

// ---------------------------------------------------------------------------
// 行に割る
// ---------------------------------------------------------------------------

/// `<pre class="fssnip">…</pre>` の中身を 1 行ずつに割る。
/// `\n` で split すると、複数行の文字列リテラルが 1 個の `<span class="s">` の中に改行を持つため
/// タグの途中で切れる。開いている span を積んでおき、改行で全部閉じて次の行で開き直す。
let splitLines (pre: string) =
    let inner =
        let m = Regex.Match(pre, @"<pre[^>]*>(?<body>.*)</pre>", RegexOptions.Singleline)
        if m.Success then m.Groups["body"].Value else pre

    let tagPattern = Regex(@"<(?<close>/?)span[^>]*>", RegexOptions.Compiled)
    let lines = ResizeArray<string>()
    let current = StringBuilder()
    let openTags = Collections.Generic.Stack<string>()

    let mutable i = 0

    let endLine () =
        for _ in 1 .. openTags.Count do
            current.Append("</span>") |> ignore

        lines.Add(current.ToString())
        current.Clear() |> ignore

        for t in Seq.rev (openTags.ToArray()) do
            current.Append(t) |> ignore

    while i < inner.Length do
        let m = tagPattern.Match(inner, i)

        let upTo = if m.Success then m.Index else inner.Length

        let text = inner.Substring(i, upTo - i)
        let parts = text.Replace("\r\n", "\n").Split('\n')

        for p in 0 .. parts.Length - 1 do
            if p > 0 then
                endLine ()

            current.Append(parts[p]) |> ignore

        if m.Success then
            current.Append(m.Value) |> ignore

            if m.Groups["close"].Value = "/" then
                if openTags.Count > 0 then
                    openTags.Pop() |> ignore
            else
                openTags.Push(m.Value)

            i <- m.Index + m.Length
        else
            i <- inner.Length

    lines.Add(current.ToString())
    List.ofSeq lines

type Baked =
    { Key: string
      Lines: string list
      TipIds: string list
      Tokens: int
      Tipped: int
      Errors: int }

/// prefix はフェンスのハッシュの先頭。通し番号にすると、フェンスが増減したときに全部ずれて
/// キャッシュが丸ごと無効になる。
let bakeFence (options: string) (maxLines: int) (digits: int) (chapter: string) (code: string) =
    let key = fenceKey chapter code
    let prelude = preludeFor chapter
    let source, insertedAt, insertedCount, _mode = applyOpens prelude code

    let errorSink = ResizeArray<string>()

    let snippets, sourceErrors =
        CodeFormatter.ParseAndCheckSource("snippet.fsx", source, Some options, None, (fun e -> errorSink.Add(e)))

    //
    // FSDOCS_TIPS_KEEP_PRELUDE=1 はわざと前置きを捨てそこねる陽性対照。捨てる処理が no-op でも
    // 数字は何も変わらないので、これが無いと効いているかを確認できない。
    let keepPrelude =
        Environment.GetEnvironmentVariable("FSDOCS_TIPS_KEEP_PRELUDE") = "1"

    let snippets =
        if keepPrelude then
            snippets
        else
            snippets |> dropPreludeLines insertedAt insertedCount

    let snippets = snippets |> truncateSnippets maxLines

    let html =
        CodeFormat.FormatHtml(
            snippets,
            prefix = "f" + key.Substring(0, 6),
            // 行番号の table は純正のスイッチで止める。後段で HTML を削る形は、出力の形が
            // 変わると黙って壊れる。
            lineNumbers = false,
            addErrors = false
        )

    let body = html.Snippets |> Array.map (fun s -> s.Content) |> String.concat "\n"

    let reided, tips = reidTips digits body html.ToolTip

    let mutable tokens = 0
    let mutable tipped = 0

    for Snippet(_, lines) in snippets do
        for Line(_, spans) in lines do
            let rec count (ss: TokenSpans) =
                for s in ss do
                    match s with
                    | TokenSpan.Token(_, _, tip) ->
                        tokens <- tokens + 1

                        if Option.isSome tip then
                            tipped <- tipped + 1
                    | TokenSpan.Error(_, _, inner) -> count inner
                    | _ -> ()

            count spans

    // FormatHtml の `<pre>` は末尾が改行で終わるので、素朴に割ると全フェンスで 1 行多くなる。
    // 本文に open が出ていないことを見てもこのずれには気づけないため、期待行数と突き合わせる。
    let expected = code.Replace("\r\n", "\n").Split('\n').Length
    let raw = splitLines reided

    let lines =
        match List.rev raw with
        | "" :: rest when List.length raw = expected + 1 -> List.rev rest
        | _ -> raw

    if List.length lines <> expected && not keepPrelude then
        eprintfn
            "[fsdocs-tips] 行数が原稿と違います: 原稿 %d 行 → 出力 %d 行（key=%s）"
            expected
            (List.length lines)
            (key.Substring(0, 8))

    let baked =
        { Key = key
          Lines = lines
          TipIds = tips.Keys |> List.ofSeq
          Tokens = tokens
          Tipped = tipped
          Errors = sourceErrors.Length + errorSink.Count }

    baked, tips
