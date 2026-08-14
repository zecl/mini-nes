module Args

type CliArgs =
    { BookRoots: string list
      OutPath: string
      Chapters: string list
      Sample: bool }

let parse (argv: string[]) : Result<CliArgs, string> =
    let rec loop i books out chapters sample =
        if i >= argv.Length then
            let bookList = List.rev books
            match bookList, out with
            | [], _ -> Error "--book がありません（原稿のディレクトリを渡してください）"
            | _, None -> Error "--out がありません（tips.json の出力先を渡してください）"
            | bs, Some o ->
                Ok
                    { BookRoots = bs
                      OutPath = o
                      Chapters = List.rev chapters
                      Sample = sample }
        else
            match argv[i] with
            | "--book" when i + 1 < argv.Length ->
                loop (i + 2) (argv[i + 1] :: books) out chapters sample
            | "--book" -> Error "--book のあとにパスがありません"
            | "--out" when i + 1 < argv.Length ->
                if out.IsSome then Error "--out は 1 回だけです"
                else loop (i + 2) books (Some argv[i + 1]) chapters sample
            | "--out" -> Error "--out のあとにパスがありません"
            | "--sample" -> loop (i + 1) books out chapters true
            | flag when flag.StartsWith("--") -> Error ("未知のフラグです: " + flag)
            | chapter -> loop (i + 1) books out (chapter :: chapters) sample

    loop 0 [] None [] false
