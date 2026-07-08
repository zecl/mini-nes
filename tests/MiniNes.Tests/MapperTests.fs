module MiniNes.Tests.MapperTests

open MiniNes
open MiniNes.Mapper
open FsUnit.Xunit
open Xunit
open System.IO

// 16 バイト iNES ヘッダ + PRG + (CHR) を組む合成カートヘルパ。
// prgBanks16 個の 16KB PRG バンクを、各バンク全バイト = バンク番号で充填する。
let private makeUxromRomBytes (prgBanks16: int) : byte[] =
    let header =
        [| 0x4Euy; 0x45uy; 0x53uy; 0x1Auy // "NES\x1A"
           byte prgBanks16 // PRG 16KB 個数
           0x00uy // CHR 0 個 = CHR-RAM
           0x20uy // byte6: mapper 下位ニブル=2（0x2_）→ mapper 2
           0x00uy // byte7: mapper 上位=0
           0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy |]
    let prg = Array.init (prgBanks16 * 16384) (fun i -> byte (i / 16384))
    Array.append header prg

[<Fact>]
let ``NROM ROM は抽象化後も $8000 から読める（回帰）`` () =
    let rom = File.ReadAllBytes(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "roms", "hello.nes"))
    let m = Machine.loadRom rom
    // hello.nes は NROM。$FFFC/$FFFD のリセットベクタが読めて PC が $8000 台に入る。
    m.Cpu.PC |> should be (greaterThanOrEqualTo 0x8000us)

[<Fact>]
let ``UxROM write は下位ビットで PrgBank を選択する`` () =
    let s = Mapper2.initial
    (Mapper2.write s 3uy).PrgBank |> should equal 3
    (Mapper2.write s 0uy).PrgBank |> should equal 0

[<Fact>]
let ``UxROM は $8000-$BFFF が可変バンク・$C000-$FFFF が最終バンク固定`` () =
    // 8×16KB。各バンク全バイト = バンク番号。
    let cart = Cartridge.parseINes (makeUxromRomBytes 8)
    // 初期バンク 0
    Mapper2.cpuRead Mapper2.initial cart 0x8000us |> should equal 0uy // bank 0
    Mapper2.cpuRead Mapper2.initial cart 0xC000us |> should equal 7uy // 最終バンク(7)固定
    // バンク 3 を選択
    let s = Mapper2.write Mapper2.initial 3uy
    Mapper2.cpuRead s cart 0x8000us |> should equal 3uy // bank 3
    Mapper2.cpuRead s cart 0xBFFFus |> should equal 3uy // 可変窓の末尾も bank 3
    Mapper2.cpuRead s cart 0xC000us |> should equal 7uy // 最終バンクは不変

[<Fact>]
let ``UxROM は $8000 書き込みで Bus 読みのバンクが切り替わる（経路全体）`` () =
    // 8×16KB・各バンク全バイト = バンク番号の合成 UxROM ROM。
    let m = Machine.loadRom (makeUxromRomBytes 8)
    let bus0 = m.Bus

    // 初期（バンク 0）: $8000 = bank 0、$C000 = 最終バンク(7)固定。
    fst (Bus.read bus0 0x8000us) |> should equal 0uy
    fst (Bus.read bus0 0xC000us) |> should equal 7uy

    // $8000 へ 5 を書く → 可変窓が bank 5 に。
    let bus1 = Bus.write bus0 0x8000us 5uy
    fst (Bus.read bus1 0x8000us) |> should equal 5uy
    fst (Bus.read bus1 0xC000us) |> should equal 7uy // 最終バンクは不変

    // さらに 2 を書く → bank 2 に。
    let bus2 = Bus.write bus1 0x8000us 2uy
    fst (Bus.read bus2 0x8000us) |> should equal 2uy

[<Fact>]
let ``UxROM はバンク数を超える選択値を modulo で wrap する`` () =
    // 4×16KB（numBanks=4）。
    let m = Machine.loadRom (makeUxromRomBytes 4)
    // 6 を書く → 6 % 4 = 2 → bank 2。
    let bus = Bus.write m.Bus 0x8000us 6uy
    fst (Bus.read bus 0x8000us) |> should equal 2uy
    // 最終バンク（$C000）は 3。
    fst (Bus.read bus 0xC000us) |> should equal 3uy

[<Fact>]
let ``未対応マッパーは loadRom で明示的に失敗する`` () =
    // mapper 99（未対応）: byte6 上位ニブル=3(0x30), byte7 上位ニブル=6(0x60) → 0x63=99。
    let header =
        [| 0x4Euy; 0x45uy; 0x53uy; 0x1Auy
           0x02uy // PRG 32KB
           0x00uy // CHR-RAM
           0x30uy // mapper 下位=3
           0x60uy // mapper 上位=6 → 0x63 = 99
           0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy |]
    let rom = Array.append header (Array.zeroCreate (2 * 16384))
    (fun () -> Machine.loadRom rom |> ignore) |> should throw typeof<System.Exception>

[<Fact>]
let ``UxROM demo ROM はバンク切替で NT に A と B の両方を書く`` () =
    let rom = File.ReadAllBytes(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "roms", "uxrom-demo.nes"))
    let mutable m = Machine.loadRom rom
    // reset は vblank を数回待ってから NT を書くので runFrame を複数回回す（表示 ON まで・上限ガード）。
    let mutable f = 0
    while f < 10 && (Machine.ppuMask m &&& 0x08uy) = 0uy do
        m <- Machine.runFrame m
        f <- f + 1
    let nt = Machine.nametable m
    // NT $2000 の書き込み先付近に 'A'=$41 と 'B'=$42 が並ぶ。
    // bank0 由来 'A' と bank1 由来 'B' が両方あることが、同一 $8000 の別バンク読みの証拠。
    (nt |> Array.contains 0x41uy) |> should equal true
    (nt |> Array.contains 0x42uy) |> should equal true

[<Fact>]
let ``UxROM demo ROM は画面ピクセルにも A と B を描く（CHR-RAM 転送込み）`` () =
    let rom = File.ReadAllBytes(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "roms", "uxrom-demo.nes"))
    let mutable m = Machine.loadRom rom
    // 表示 ON まで回し（上限ガード）、ON 後にもう 1 フレーム描いてから画面を取る。
    let mutable f = 0
    while f < 10 && (Machine.ppuMask m &&& 0x08uy) = 0uy do
        m <- Machine.runFrame m
        f <- f + 1
    let m = Machine.runFrame m
    let rgba = Machine.renderToRgba m

    // NT $208A = タイル座標 (10, 4) → 'A' は x=80..87、'B' は x=88..95（いずれも y=32..39）。
    let tilePixels (tileX: int) =
        [ for y in 32..39 do
            for x in tileX * 8 .. tileX * 8 + 7 do
                let i = (y * 256 + x) * 4
                yield rgba.[i], rgba.[i + 1], rgba.[i + 2] ]

    let a = tilePixels 10
    let b = tilePixels 11
    // 前景色が実在する（CHR-RAM が空だと全ピクセル同色＝真っ黒になる）。
    // NT のタイル番号だけ見る検証の盲点（タイル未転送でも緑になる）をここで塞ぐ。
    (a |> List.distinct |> List.length) |> should be (greaterThan 1)
    (b |> List.distinct |> List.length) |> should be (greaterThan 1)
    // 'A' と 'B' は別の字形＝同一 $8000 が選択バンクで別の中身を返した視覚的証拠。
    a |> should not' (equal b)
