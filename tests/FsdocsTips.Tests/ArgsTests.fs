module ArgsTests

open Xunit
open Args

[<Fact>]
let ``--book と --out が揃えば Ok`` () =
    match parse [| "--book"; "ja"; "--out"; "tips.json" |] with
    | Error e -> failwith e
    | Ok a ->
        Assert.Equal<string list>([ "ja" ], a.BookRoots)
        Assert.Equal("tips.json", a.OutPath)
        Assert.Empty(a.Chapters)
        Assert.False(a.Sample)

[<Fact>]
let ``--book は複数回`` () =
    match parse [| "--book"; "ja"; "--book"; "en"; "--out"; "t.json" |] with
    | Error e -> failwith e
    | Ok a -> Assert.Equal<string list>([ "ja"; "en" ], a.BookRoots)

[<Fact>]
let ``残りの位置引数は章名`` () =
    match parse [| "--book"; "ja"; "--out"; "t.json"; "02-cpu"; "03-ppu" |] with
    | Error e -> failwith e
    | Ok a -> Assert.Equal<string list>([ "02-cpu"; "03-ppu" ], a.Chapters)

[<Fact>]
let ``--sample が立つ`` () =
    match parse [| "--book"; "ja"; "--out"; "t.json"; "--sample" |] with
    | Error e -> failwith e
    | Ok a -> Assert.True(a.Sample)

[<Fact>]
let ``--book が無いと Error`` () =
    match parse [| "--out"; "t.json" |] with
    | Ok _ -> failwith "expected Error"
    | Error e -> Assert.Contains("--book", e)

[<Fact>]
let ``--out が無いと Error`` () =
    match parse [| "--book"; "ja" |] with
    | Ok _ -> failwith "expected Error"
    | Error e -> Assert.Contains("--out", e)

[<Fact>]
let ``未知のフラグは Error`` () =
    match parse [| "--book"; "ja"; "--out"; "t.json"; "--input"; "x" |] with
    | Ok _ -> failwith "expected Error"
    | Error e -> Assert.Contains("--input", e)
