module MiniNes.Tests.ExecuteArithTests

open Xunit
open FsUnit.Xunit
open MiniNes
open MiniNes.Cpu

// 演算・論理・比較の検証。特に ADC/SBC の V（符号付きオーバーフロー）と C（キャリー）境界を網羅する。

// A と、RAM[0] に置いた即値 M、キャリー初期値から ADC を実行して CpuState を返す。
let private adcAM (a: byte) (m: byte) (carryIn: bool) : CpuState =
    let bus = Bus.initial ()
    bus.Ram.[0] <- m
    let p = if carryIn then StatusFlags.U ||| StatusFlags.C else StatusFlags.U
    let ctx = { Cpu = { CpuState.initial with A = a; P = p }; Bus = bus }

    match Execute.adc ctx { Address = 0x0000us; ExtraCycles = 0 } with
    | Ok c -> c.Cpu
    | Error e -> failwithf "%A" e

let private sbcAM (a: byte) (m: byte) (carryIn: bool) : CpuState =
    let bus = Bus.initial ()
    bus.Ram.[0] <- m
    let p = if carryIn then StatusFlags.U ||| StatusFlags.C else StatusFlags.U
    let ctx = { Cpu = { CpuState.initial with A = a; P = p }; Bus = bus }

    match Execute.sbc ctx { Address = 0x0000us; ExtraCycles = 0 } with
    | Ok c -> c.Cpu
    | Error e -> failwithf "%A" e

[<Fact>]
let ``ADC 0x50+0x50 は V=1 N=1 C=0（正+正=負のオーバーフロー）`` () =
    let cpu = adcAM 0x50uy 0x50uy false
    cpu.A |> should equal 0xA0uy
    StatusFlags.isSet cpu.P StatusFlags.V |> should equal true
    StatusFlags.isSet cpu.P StatusFlags.N |> should equal true
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal false

[<Fact>]
let ``ADC 0x50+0xD0 は V=0 C=1（正+負=正常・キャリー）`` () =
    let cpu = adcAM 0x50uy 0xD0uy false
    cpu.A |> should equal 0x20uy
    StatusFlags.isSet cpu.P StatusFlags.V |> should equal false
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal true

[<Fact>]
let ``ADC 0xD0+0x90 は V=1 C=1（負+負=正のオーバーフロー）`` () =
    let cpu = adcAM 0xD0uy 0x90uy false
    cpu.A |> should equal 0x60uy
    StatusFlags.isSet cpu.P StatusFlags.V |> should equal true
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal true

[<Fact>]
let ``ADC はキャリー入力を足す`` () =
    let cpu = adcAM 0x00uy 0x00uy true
    cpu.A |> should equal 0x01uy
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal false

[<Fact>]
let ``SBC 0x50-0x30(C=1) は 0x20 C=1 V=0（借り無し）`` () =
    // SBC は C=1 で借り無し。0x50 - 0x30 = 0x20。
    let cpu = sbcAM 0x50uy 0x30uy true
    cpu.A |> should equal 0x20uy
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal true
    StatusFlags.isSet cpu.P StatusFlags.V |> should equal false

[<Fact>]
let ``SBC 0x50-0xB0(C=1) は V=1（正-負=負のオーバーフロー）`` () =
    // 0x50 - 0xB0 = 0x50 + 0x4F + 1 = 0xA0。符号: 正 - 負 → 負でオーバーフロー。
    let cpu = sbcAM 0x50uy 0xB0uy true
    cpu.A |> should equal 0xA0uy
    StatusFlags.isSet cpu.P StatusFlags.V |> should equal true
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal false

[<Fact>]
let ``AND/ORA/EOR は A と M のビット演算で Z_N 更新`` () =
    let bus = Bus.initial ()
    bus.Ram.[0] <- 0x0Fuy
    let ctx = { Cpu = { CpuState.initial with A = 0xF0uy; P = StatusFlags.U }; Bus = bus }
    let res = { Address = 0x0000us; ExtraCycles = 0 }
    (Execute.andOp ctx res |> Result.map (fun c -> c.Cpu.A)) |> should equal (Ok 0x00uy)
    (Execute.ora ctx res |> Result.map (fun c -> c.Cpu.A)) |> should equal (Ok 0xFFuy)
    (Execute.eor ctx res |> Result.map (fun c -> c.Cpu.A)) |> should equal (Ok 0xFFuy)

[<Fact>]
let ``CMP は A>=M で C、A=M で Z を立てる`` () =
    let bus = Bus.initial ()
    bus.Ram.[0] <- 0x20uy
    let ctx = { Cpu = { CpuState.initial with A = 0x20uy; P = StatusFlags.U }; Bus = bus }

    match Execute.cmp ctx { Address = 0x0000us; ExtraCycles = 0 } with
    | Ok c ->
        StatusFlags.isSet c.Cpu.P StatusFlags.C |> should equal true
        StatusFlags.isSet c.Cpu.P StatusFlags.Z |> should equal true
    | Error e -> failwithf "%A" e
