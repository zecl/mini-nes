namespace MiniNes.Input

/// NES 標準コントローラのボタン。bit 配置の単一ソース。
type NesButton =
    | A
    | B
    | Select
    | Start
    | Up
    | Down
    | Left
    | Right

module NesButton =
    /// ボタン→シフトレジスタ bit 位置（0=最初に読み出す=A）
    let bit =
        function
        | A -> 0
        | B -> 1
        | Select -> 2
        | Start -> 3
        | Up -> 4
        | Down -> 5
        | Left -> 6
        | Right -> 7

/// キー型に依存しない（型引数 'K）入力マッパ。framework の Key 型を持ち込まない。
module InputMapper =
    /// ポーリング型: 「そのキーが押下中か」述語からボタンバイトを生成する
    let readPolled (map: ('K * NesButton) list) (isDown: 'K -> bool) : byte =
        map
        |> List.fold (fun acc (k, b) -> if isDown k then acc ||| (1uy <<< NesButton.bit b) else acc) 0uy
