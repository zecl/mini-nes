namespace MiniNes.Cpu

// 命令が「どうオペランドを取るか」を型で表す。第2部の見せ場＝判別共用体。
// 第1部のフラット match では「LDA #」「LDA abs」「LDA abs,X」が別ケースで重複していた。
// モードを型に切り出すと LDA × { Immediate; Absolute; AbsoluteX } に畳める。
type AddressingMode =
    | Implied
    | Accumulator
    | Immediate
    | ZeroPage
    | ZeroPageX
    | ZeroPageY
    | Absolute
    | AbsoluteX
    | AbsoluteY
    | Indirect // JMP ($1234) でのみ使用
    | IndirectX // プリインデックス間接（Indirect,X）
    | IndirectY // ポストインデックス間接（Indirect,Y）
    | Relative // 分岐命令でのみ使用

// アドレッシング解決の結果。実効アドレスと、ページ跨ぎで生じる追加サイクル数。
type AddressResolution = { Address: uint16; ExtraCycles: int }
