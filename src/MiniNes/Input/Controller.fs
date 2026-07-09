namespace MiniNes.Input

/// NES 標準コントローラ（4021 シフトレジスタ）の状態。
/// CPU は $4016 への書き込みでストローブし、読み出しで 1bit ずつシリアルに取得する。
type ControllerState =
    { // 各ビット = 押下(1)。bit0=A, 1=B, 2=Select, 3=Start, 4=Up, 5=Down, 6=Left, 7=Right
      Buttons: byte
      // ストローブ（$4016 bit0）が High の間はシフトレジスタを A で再ロードし続ける
      Strobe: bool
      // 次に読み出すビット位置（0..8）。8 以降は 1 を返す
      ShiftIndex: int }

module Controller =

    let initial: ControllerState =
        { Buttons = 0uy
          Strobe = false
          ShiftIndex = 0 }

    /// フロントエンドからのボタン状態反映
    let setButtons (state: ControllerState) (buttons: byte) : ControllerState = { state with Buttons = buttons }

    /// $4016 への書き込み（bit0 = ストローブ）。
    /// High の間は読み出し位置を 0 に固定し、Low に落ちた時点からシリアル読み出しが始まる。
    let writeStrobe (state: ControllerState) (value: byte) : ControllerState =
        let strobe = value &&& 1uy <> 0uy

        if strobe then
            { state with
                Strobe = true
                ShiftIndex = 0 }
        else
            { state with Strobe = false }

    /// $4016 の読み出し。bit0 にシリアルビットを返す。
    /// ストローブ中は常に A（bit0）を返し、シフトは進めない。
    /// ストローブ解除後は A,B,Select,Start,Up,Down,Left,Right の順に 8 回、
    /// 以降は 1 を返す（実機の 4021 オープン挙動の近似）。
    let read (state: ControllerState) : ControllerState * byte =
        if state.Strobe then
            (state, state.Buttons &&& 1uy)
        else
            let bit =
                if state.ShiftIndex < 8 then
                    (state.Buttons >>> state.ShiftIndex) &&& 1uy
                else
                    1uy

            ({ state with
                ShiftIndex = min 8 (state.ShiftIndex + 1) },
             bit)
