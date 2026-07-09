module MiniNes.Tests.InputTests

open MiniNes
open MiniNes.Input
open FsUnit.Xunit
open Xunit

[<Fact>]
let ``ストローブ解除後は A,B,Select,Start,Up,Down,Left,Right の順に 8 回読める`` () =
    // A(bit0) と Start(bit3) と Right(bit7) を押した状態
    let c = Controller.setButtons Controller.initial 0b10001001uy
    let c = Controller.writeStrobe c 1uy // ストローブ High
    let c = Controller.writeStrobe c 0uy // 解除 → ここからシリアル読み
    let mutable state = c
    let bits =
        [ for _ in 1..8 ->
            let s', bit = Controller.read state
            state <- s'
            bit ]
    bits |> should equal [ 1uy; 0uy; 0uy; 1uy; 0uy; 0uy; 0uy; 1uy ]

[<Fact>]
let ``9 回目以降の読みは 1 を返す（4021 オープン挙動の近似）`` () =
    let c = Controller.writeStrobe (Controller.writeStrobe Controller.initial 1uy) 0uy
    let mutable state = c
    for _ in 1..8 do
        let s', _ = Controller.read state
        state <- s'
    let _, bit9 = Controller.read state
    bit9 |> should equal 1uy

[<Fact>]
let ``ストローブ High 中の読みは常に A を返しシフトが進まない`` () =
    let c = Controller.setButtons Controller.initial 0b00000001uy // A 押下
    let c = Controller.writeStrobe c 1uy
    let s1, b1 = Controller.read c
    let s2, b2 = Controller.read s1
    b1 |> should equal 1uy
    b2 |> should equal 1uy
    s2.ShiftIndex |> should equal 0

[<Fact>]
let ``ストローブ再アサートで読み出し位置が 0 に戻る`` () =
    let c = Controller.setButtons Controller.initial 0b00000001uy // A 押下
    let c = Controller.writeStrobe (Controller.writeStrobe c 1uy) 0uy
    let s1, _ = Controller.read c // 1 回読んで位置を進める
    let s2 = Controller.writeStrobe (Controller.writeStrobe s1 1uy) 0uy // 再ストローブ
    let _, bit = Controller.read s2
    bit |> should equal 1uy // 先頭（A）から読み直し

[<Fact>]
let ``readPolled はキー押下からボタンバイトを合成する`` () =
    let map = [ "x", NesButton.A; "enter", NesButton.Start ]
    InputMapper.readPolled map (fun k -> k = "x") |> should equal 0b00000001uy
    InputMapper.readPolled map (fun _ -> true) |> should equal 0b00001001uy
    InputMapper.readPolled map (fun _ -> false) |> should equal 0uy

open MiniNes.Input

// Bus 単体（Cart/Ppu 不要）でコントローラ配線を検証するヘルパ。
let private freshBus () = Bus.initial ()

[<Fact>]
let ``Bus 経由: $4016 ストローブ→シリアル 8 連読で注入ボタンが順に出る`` () =
    let bus = freshBus ()
    let bus = { bus with Controller = Controller.setButtons bus.Controller 0b00001001uy } // A+Start
    let bus = Bus.write bus 0x4016us 1uy
    let bus = Bus.write bus 0x4016us 0uy
    let mutable b = bus
    let bits =
        [ for _ in 1..8 ->
            let v, b' = Bus.read b 0x4016us
            b <- b'
            v &&& 1uy ]
    bits |> should equal [ 1uy; 0uy; 0uy; 1uy; 0uy; 0uy; 0uy; 0uy ]

[<Fact>]
let ``Bus 経由: $4017 の読みは 0 固定（2P 未接続の現仕様を特性化）`` () =
    let bus = freshBus ()
    fst (Bus.read bus 0x4017us) |> should equal 0uy
