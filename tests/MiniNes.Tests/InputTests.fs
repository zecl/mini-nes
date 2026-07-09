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

open System.IO

let private loadInputDemo () =
    let rom = File.ReadAllBytes(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "roms", "input-demo.nes"))
    Machine.loadRom rom

/// 表示 ON まで回し、さらに n フレーム走らせる（MachineTests.runUntilDisplayOn と同じ理由）。
let private runFrames (m: Machine.Machine) (n: int) : Machine.Machine =
    let mutable m = m
    let mutable f = 0
    while f < 10 && (Machine.ppuMask m &&& 0x08uy) = 0uy do
        m <- Machine.runFrame m
        f <- f + 1
    for _ in 1..n do
        m <- Machine.runFrame m
    m

[<Fact>]
let ``入力デモ ROM: A+Start 注入で NT に 'A' と 'T' が現れ他は '.'`` () =
    let m = Machine.setButtons (loadInputDemo ()) 0b00001001uy // A+Start
    let m = runFrames m 3
    let nt = Machine.nametable m
    nt |> Array.contains 0x41uy |> should equal true // 'A'
    nt |> Array.contains 0x54uy |> should equal true // 'T'(Start)
    nt |> Array.contains 0x42uy |> should equal false // 'B' は非押下
    nt |> Array.contains 0x52uy |> should equal false // 'R' は非押下
    nt |> Array.contains 0x2Euy |> should equal true // '.' が存在（非押下マス）

[<Fact>]
let ``入力デモ ROM: 注入を Right のみに変えると表示が追従する`` () =
    let m = Machine.setButtons (loadInputDemo ()) 0b10000000uy // Right
    let m = runFrames m 3
    let nt = Machine.nametable m
    nt |> Array.contains 0x52uy |> should equal true // 'R'
    nt |> Array.contains 0x41uy |> should equal false // 'A' は非押下

[<Fact>]
let ``入力デモ ROM: 表示に前景色が実在する（真っ黒でない）`` () =
    let m = Machine.setButtons (loadInputDemo ()) 0b00000001uy
    let m = runFrames m 3
    let rgba = Machine.renderToRgba m
    // 背景色（パレット $0F=黒）以外のピクセルが存在する（MapperTests の実ピクセル検証と同型）
    let mutable hasForeground = false
    for i in 0 .. 4 .. rgba.Length - 4 do
        if rgba.[i] <> rgba.[0] || rgba.[i + 1] <> rgba.[1] || rgba.[i + 2] <> rgba.[2] then
            hasForeground <- true
    hasForeground |> should equal true
