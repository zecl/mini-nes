module MiniNes.Tests.ExecuteShiftTests

open Xunit
open FsUnit.Xunit
open MiniNes
open MiniNes.Cpu

let private ctx0 (cpu: CpuState) : CpuStepContext = { Cpu = cpu; Bus = Bus.initial () }
let private res (addr: uint16) : AddressResolution = { Address = addr; ExtraCycles = 0 }

let private cpuOf =
    function
    | Ok(c: CpuStepContext) -> c.Cpu
    | Error e -> failwithf "%A" e

[<Fact>]
let ``ASL A は bit7 を C へ出し左シフト`` () =
    let cpu = Execute.aslA (ctx0 { CpuState.initial with A = 0x81uy; P = StatusFlags.U }) (res 0us) |> cpuOf
    cpu.A |> should equal 0x02uy
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal true

[<Fact>]
let ``LSR A は bit0 を C へ出し右シフト`` () =
    let cpu = Execute.lsrA (ctx0 { CpuState.initial with A = 0x01uy; P = StatusFlags.U }) (res 0us) |> cpuOf
    cpu.A |> should equal 0x00uy
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal true
    StatusFlags.isSet cpu.P StatusFlags.Z |> should equal true

[<Fact>]
let ``ROL A はキャリー入力を bit0 へ入れる`` () =
    // A=0x80, C=1 → 左ローテート: (0x80<<1)|1 = 0x01、bit7=1 が C へ
    let cpu = Execute.rolA (ctx0 { CpuState.initial with A = 0x80uy; P = StatusFlags.U ||| StatusFlags.C }) (res 0us) |> cpuOf
    cpu.A |> should equal 0x01uy
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal true

[<Fact>]
let ``ROR A はキャリー入力を bit7 へ入れる`` () =
    // A=0x01, C=1 → 右ローテート: (0x01>>1)|0x80 = 0x80、bit0=1 が C へ
    let cpu = Execute.rorA (ctx0 { CpuState.initial with A = 0x01uy; P = StatusFlags.U ||| StatusFlags.C }) (res 0us) |> cpuOf
    cpu.A |> should equal 0x80uy
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal true
    StatusFlags.isSet cpu.P StatusFlags.N |> should equal true

[<Fact>]
let ``ASL メモリ版は RMW で書き戻す`` () =
    let ctx = ctx0 { CpuState.initial with P = StatusFlags.U }
    ctx.Bus.Ram.[0x10] <- 0x40uy

    match Execute.aslM ctx (res 0x0010us) with
    | Ok c -> fst (Bus.read c.Bus 0x0010us) |> should equal 0x80uy
    | Error e -> failwithf "%A" e

[<Fact>]
let ``INC メモリは +1 し 0xFF で 0x00 へ折り返す`` () =
    let ctx = ctx0 CpuState.initial
    ctx.Bus.Ram.[0x10] <- 0xFFuy

    match Execute.inc ctx (res 0x0010us) with
    | Ok c ->
        fst (Bus.read c.Bus 0x0010us) |> should equal 0x00uy
        StatusFlags.isSet c.Cpu.P StatusFlags.Z |> should equal true
    | Error e -> failwithf "%A" e

[<Fact>]
let ``DEX は X を -1 し 0x00 で 0xFF へ折り返す`` () =
    let cpu = Execute.dex (ctx0 { CpuState.initial with X = 0x00uy }) (res 0us) |> cpuOf
    cpu.X |> should equal 0xFFuy
    StatusFlags.isSet cpu.P StatusFlags.N |> should equal true

[<Fact>]
let ``INY は Y を +1 する`` () =
    let cpu = Execute.iny (ctx0 { CpuState.initial with Y = 0x0Fuy }) (res 0us) |> cpuOf
    cpu.Y |> should equal 0x10uy
