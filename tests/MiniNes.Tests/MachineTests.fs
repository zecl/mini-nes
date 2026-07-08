module MiniNes.Tests.MachineTests

open MiniNes
open FsUnit.Xunit
open Xunit
open System.IO

let private romPath =
    Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "roms", "hello.nes")

// hello はリセットで vblank を数回待つので runFrame を複数回回す（上限ガード付き）。
let private runUntilDisplayOn (m: Machine.Machine) : Machine.Machine =
    let mutable m = m
    let mutable f = 0
    while f < 10 && (Machine.ppuMask m &&& 0x08uy) = 0uy do
        m <- Machine.runFrame m
        f <- f + 1
    m

[<Fact>]
let ``hello_nesを実行するとネームテーブルにHが書かれる`` () =
    let rom = File.ReadAllBytes romPath
    let m = Machine.loadRom rom
    // ★runFrame は新しい Machine を返すので受け直す（実 Status 化により毎フレーム PPU を駆動）。
    let m = runUntilDisplayOn m
    // 'H' = $48（CHR グリフ配置に合わせる）。中央付近タイルに出現
    let vram = Machine.nametable m
    Array.contains 0x48uy vram |> should equal true

[<Fact>]
let ``表示ONビットが立つ`` () =
    let rom = File.ReadAllBytes romPath
    let m = Machine.loadRom rom
    let m = runUntilDisplayOn m
    (Machine.ppuMask m &&& 0x08uy) |> should equal 0x08uy // 背景表示 ON
