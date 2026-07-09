namespace MiniNes.Frontend

open Silk.NET.Input
open MiniNes.Input

/// キーボード → NES 標準コントローラのボタンバイト変換。
/// bit 配置は MiniNes.Input.NesButton が単一ソース（bit0=A .. bit7=Right）。
module Input =

    // 1P デフォルトマッピング（Silk.NET のキー → NES ボタン）
    let private map =
        [ Key.X, NesButton.A
          Key.Z, NesButton.B
          Key.ShiftRight, NesButton.Select
          Key.Enter, NesButton.Start
          Key.Up, NesButton.Up
          Key.Down, NesButton.Down
          Key.Left, NesButton.Left
          Key.Right, NesButton.Right ]

    /// 現在の押下状態からボタンバイトを生成する
    let readButtons (kb: IKeyboard) : byte =
        InputMapper.readPolled map kb.IsKeyPressed
