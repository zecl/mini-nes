module MiniNes.Tests.SaveStateTests

open System.IO
open MiniNes
open MiniNes.Machine
open MiniNes.SaveStateDto
open FsUnit.Xunit
open Xunit

let private helloPath =
    Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "roms", "hello.nes")

let private runFrames (m: Machine) (n: int) : Machine =
    let mutable m = m

    for _ in 1..n do
        m <- runFrame m

    m

[<Fact>]
let ``toDto→applyDto で CPU PC と RAM が往復する`` () =
    let rom = File.ReadAllBytes helloPath
    let m0 = loadRom rom |> fun m -> runFrames m 5

    match SaveState.toDto m0 with
    | Error e -> failwith (string e)
    | Ok dto ->
        // 別インスタンスに load してから apply（ROM 紐づけの正規経路）
        let fresh = loadRom rom

        match SaveState.applyDto fresh dto with
        | Error e -> failwith (string e)
        | Ok m1 ->
            m1.Cpu.PC |> should equal m0.Cpu.PC
            m1.Cpu.A |> should equal m0.Cpu.A
            m1.Bus.Ram |> should equal m0.Bus.Ram

[<Fact>]
let ``serialize→deserialize ラウンドトリップ`` () =
    let rom = File.ReadAllBytes helloPath
    let m0 = loadRom rom |> fun m -> runFrames m 3

    match SaveState.toDto m0 with
    | Error e -> failwith (string e)
    | Ok dto ->
        let bytes = SaveState.serialize dto

        match SaveState.deserialize bytes with
        | Error e -> failwith (string e)
        | Ok dto' ->
            dto'.FormatVersion |> should equal FormatVersion
            dto'.RomHash |> should equal dto.RomHash
            dto'.Cpu.PC |> should equal dto.Cpu.PC
            dto'.Ram |> should equal dto.Ram

            match SaveState.applyDto (loadRom rom) dto' with
            | Error e -> failwith (string e)
            | Ok m1 -> m1.Cpu.PC |> should equal m0.Cpu.PC

[<Fact>]
let ``FormatVersion 不一致は Error で現状を壊さない`` () =
    let rom = File.ReadAllBytes helloPath
    let m = loadRom rom
    let pcBefore = m.Cpu.PC

    match SaveState.toDto m with
    | Error e -> failwith (string e)
    | Ok dto ->
        let bad = { dto with FormatVersion = 999 }

        match SaveState.applyDto m bad with
        | Ok _ -> failwith "版不一致なのに Ok になった"
        | Error e ->
            e |> should equal (FormatVersionMismatch(999, FormatVersion))
            m.Cpu.PC |> should equal pcBefore

[<Fact>]
let ``別 ROM のセーブは RomHash で Error`` () =
    let hello = File.ReadAllBytes helloPath
    let mHello = loadRom hello |> fun m -> runFrames m 2

    match SaveState.toDto mHello with
    | Error e -> failwith (string e)
    | Ok dto ->
        // nestest があれば別 ROM として使う。無ければ hello を少し改変した偽カートで代用しない
        // （parse が落ちる）—— nestest を優先。
        let nestestPath =
            Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "roms", "nestest.nes")

        if File.Exists nestestPath then
            let mOther = loadRom (File.ReadAllBytes nestestPath)

            match SaveState.applyDto mOther dto with
            | Ok _ -> failwith "別 ROM なのに Ok"
            | Error e -> e |> should equal RomMismatch
        else
            // nestest が無い環境ではハッシュ改ざんで代用
            let bad = { dto with RomHash = "deadbeef" }

            match SaveState.applyDto mHello bad with
            | Ok _ -> failwith "ハッシュ改ざんで Ok"
            | Error e -> e |> should equal RomMismatch

[<Fact>]
let ``slotFileName は ROM 名とスロット番号を含む`` () =
    let name = SaveState.slotFileName "SuperMario.nes" 1
    name |> should equal "SuperMario.slot1.savestate.json"

[<Fact>]
let ``ロード後もさらにフレームを進められる（決定論の緩い検査）`` () =
    let rom = File.ReadAllBytes helloPath
    let m0 = loadRom rom |> fun m -> runFrames m 4

    match SaveState.toDto m0 with
    | Error e -> failwith (string e)
    | Ok dto ->
        match SaveState.applyDto (loadRom rom) dto with
        | Error e -> failwith (string e)
        | Ok m1 ->
            let m2 = runFrames m1 2
            // 止まらず FrameCount が進むこと
            match m2.Bus.Ppu with
            | None -> failwith "PPU が無い"
            | Some p -> p.FrameCount |> should be (greaterThan 0UL)
