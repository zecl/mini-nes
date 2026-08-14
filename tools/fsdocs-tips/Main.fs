module Main

open System
open System.Collections.Generic
open System.Diagnostics
open System.IO
open System.Reflection
open System.Text
open System.Text.Json
open System.Text.Json.Nodes
open Probe
open Bake

/// ハッシュの桁数。衝突してもビルドは緑のまま別の型が出るだけで機械では止まらないため、
/// サイト全体のユニーク tip 数を数えて衝突しない幅を確かめてから決める。
[<Literal>]
let HashDigits = 12

let private repoRootOf () =
    let asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)
    Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "..", ".."))

[<EntryPoint>]
let main argv =
    Console.OutputEncoding <- Encoding.UTF8

    let parsed =
        match Args.parse argv with
        | Error e ->
            eprintfn "%s" e
            exit 2
        | Ok a -> a

    for bookRoot in parsed.BookRoots do
        if not (Directory.Exists bookRoot) then
            eprintfn "--book のディレクトリがありません: %s" bookRoot
            exit 2

    let chapters =
        match parsed.Chapters with
        | [] ->
            [ "02-cpu"
              "01-hello-world"
              "03-ppu"
              "04-mapper"
              "05-play"
              "07-savestate"
              "00-overview"
              "06-apu"
              "08-fable" ]
        | xs -> xs

    let outPath = parsed.OutPath
    let asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)
    let miniNes = Path.Combine(asmDir, "MiniNes.dll")
    let fsharpCore = Path.Combine(asmDir, "FSharp.Core.dll")

    if not (File.Exists miniNes) then
        eprintfn "MiniNes.dll がありません: %s" miniNes
        exit 1

    let root = repoRootOf ()

    // 前置きは DLL から作る。手で並べると教材のモジュールが増えたときに追随しない
    Bake.maximalPrelude <- maximalOpens miniNes

    let refs = [ miniNes; fsharpCore ] |> List.filter File.Exists
    let options = refs |> List.map (fun r -> $"-r:\"{r}\"") |> String.concat " "

    let ffVersion =
        typeof<FSharp.Formatting.CodeFormat.Snippet>.Assembly.GetName().Version
        |> string

    // fingerprint は出力を変えうる入力を全部覆っているときだけ、生成物の使い回しが正しくなる。
    let fingerprint =
        [ "truncation=" + TruncationVersion
          "maxLines=" + string DefaultTipMaxLines
          "digits=" + string HashDigits
          "ff=" + ffVersion
          // 前置きは章ごとに違うので、1 章ぶんだけ入れると並べ替えの規則を変えても fingerprint が動かない
          "prelude="
          + String.Join(";", chapters |> List.map (fun c -> c + ":" + String.Join("|", preludeFor c)))
          "refs=" + String.Join("|", refs |> List.map Path.GetFileName)
          "minines=" + hashFile miniNes ]
        |> String.concat "\n"
        |> hashText

    let previous =
        if File.Exists outPath then
            try
                let node = JsonNode.Parse(File.ReadAllText outPath)

                if node["fingerprint"].GetValue<string>() = fingerprint then
                    Some node
                else
                    None
            with _ ->
                None
        else
            None

    let reusable = Dictionary<string, JsonNode>(StringComparer.Ordinal)
    let reusableTips = Dictionary<string, string>(StringComparer.Ordinal)

    match previous with
    | Some node ->
        for kv in node["fences"].AsObject() do
            reusable[kv.Key] <- kv.Value

        for kv in node["tips"].AsObject() do
            reusableTips[kv.Key] <- kv.Value.GetValue<string>()
    | None -> ()

    let fences =
        parsed.BookRoots
        |> List.collect extractFences
        |> List.filter (fun f -> chapters |> List.contains f.Chapter)

    printfn "fsdocs-tips … 章: %s ／ フェンス: %d" (String.Join(", ", chapters)) (List.length fences)
    printfn "  fingerprint: %s" (fingerprint.Substring(0, 16))

    printfn
        "  前回の生成物: %s"
        (if previous.IsSome then
             $"使える（{reusable.Count} 件）"
         else
             "使えない（全部 焼き直す）")

    if parsed.Sample then
        let f = fences |> List.head
        let baked, tips = bakeFence options DefaultTipMaxLines HashDigits f.Chapter f.Code
        printfn "\n=== %s:%d ===" f.File f.StartLine

        for l in baked.Lines |> List.truncate 18 do
            printfn "| %s" l

        printfn "\n--- tips (%d) ---" tips.Count

        for kv in tips |> Seq.truncate 3 do
            printfn "[%s] %s" kv.Key (kv.Value.Substring(0, min 300 kv.Value.Length))

        exit 0

    let outFences = JsonObject()
    let outTips = JsonObject()

    for k in reusableTips.Keys do
        outTips[k] <- JsonValue.Create(reusableTips[k])

    let sw = Stopwatch.StartNew()
    let mutable baked = 0
    let mutable reused = 0
    let mutable tokens = 0
    let mutable tipped = 0
    let mutable errored = 0

    for f in fences do
        // キーは章込み。本文だけだと同名フェンスが章を跨いで衝突する
        let key = fenceKey f.Chapter f.Code

        match reusable.TryGetValue key with
        | true, node when not (outFences.ContainsKey key) ->
            outFences[key] <- node.DeepClone()
            reused <- reused + 1
        | _ when outFences.ContainsKey key -> ()
        | _ ->
            let b, tips = bakeFence options DefaultTipMaxLines HashDigits f.Chapter f.Code
            baked <- baked + 1
            tokens <- tokens + b.Tokens
            tipped <- tipped + b.Tipped

            if b.Errors > 0 then
                errored <- errored + 1

            let entry = JsonObject()
            let lineArr = JsonArray()

            for l in b.Lines do
                lineArr.Add(JsonValue.Create(l))

            entry["lines"] <- lineArr
            let ids = JsonArray()

            for id in b.TipIds do
                ids.Add(JsonValue.Create(id))

            entry["tips"] <- ids
            outFences[key] <- entry

            for kv in tips do
                outTips[kv.Key] <- JsonValue.Create(kv.Value)

    sw.Stop()

    let doc = JsonObject()
    doc["fingerprint"] <- JsonValue.Create(fingerprint)
    doc["truncationVersion"] <- JsonValue.Create(TruncationVersion)
    doc["tipMaxLines"] <- JsonValue.Create(DefaultTipMaxLines)
    doc["hashDigits"] <- JsonValue.Create(HashDigits)
    let chArr = JsonArray()

    for c in chapters do
        chArr.Add(JsonValue.Create(c))

    doc["chapters"] <- chArr
    doc["fences"] <- outFences
    doc["tips"] <- outTips

    Directory.CreateDirectory(Path.GetDirectoryName outPath) |> ignore
    File.WriteAllText(outPath, doc.ToJsonString(JsonSerializerOptions(WriteIndented = false)), UTF8Encoding(false))

    printfn ""
    printfn "焼いた: %d ／ 使い回し: %d ／ 合計フェンス: %d" baked reused outFences.Count
    printfn "ユニーク tip: %d（ハッシュ %d 桁）" outTips.Count HashDigits

    printfn
        "トークン: %d ／ うち tipped: %d（%.1f%%）"
        tokens
        tipped
        (if tokens = 0 then
             0.0
         else
             100.0 * float tipped / float tokens)

    printfn "エラーを含むフェンス: %d / %d" errored (List.length fences)
    printfn "所要: %.1f 秒" sw.Elapsed.TotalSeconds
    let outDisplay =
        if Path.IsPathRooted outPath then
            outPath
        else
            Path.GetRelativePath(root, Path.GetFullPath outPath)

    printfn "出力: %s（%.0f KB）" outDisplay (float (FileInfo(outPath).Length) / 1024.0)
    0
