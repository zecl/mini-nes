module MiniNes.Tests.MachineTests

open MiniNes
open FsUnit.Xunit
open Xunit
open System.IO

let private romPath =
    Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "roms", "hello.nes")

[<Fact>]
let ``hello_nesを実行するとネームテーブルにHが書かれる`` () =
    let rom = File.ReadAllBytes romPath
    let m = Machine.loadRom rom
    // ★runUntilForever は新しい Machine を返すので受け直す。
    let m = Machine.runUntilForever m 100000
    // 'H' = $48（CHR グリフ配置に合わせる）。中央付近タイルに出現
    let vram = Machine.nametable m
    Array.contains 0x48uy vram |> should equal true

[<Fact>]
let ``表示ONビットが立つ`` () =
    let rom = File.ReadAllBytes romPath
    let m = Machine.loadRom rom
    let m = Machine.runUntilForever m 100000
    (Machine.ppuMask m &&& 0x08uy) |> should equal 0x08uy // 背景表示 ON
