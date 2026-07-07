module MiniNes.Tests.ExecuteLoadStoreTests

open Xunit
open FsUnit.Xunit
open MiniNes
open MiniNes.Cpu

// ロード/ストア/転送/フラグ操作命令の検証。r:AddressResolution を直接渡して Execute を試す。
let private ctx0 (cpu: CpuState) : CpuStepContext = { Cpu = cpu; Bus = Bus.initial () }
let private res (addr: uint16) : AddressResolution = { Address = addr; ExtraCycles = 0 }

let private cpuOf =
    function
    | Ok(c: CpuStepContext) -> c.Cpu
    | Error e -> failwithf "%A" e

[<Fact>]
let ``LDY はメモリ値を Y に入れ Z_N 更新`` () =
    let ctx = ctx0 CpuState.initial
    ctx.Bus.Ram.[0x10] <- 0x00uy
    let cpu = Execute.ldy ctx (res 0x0010us) |> cpuOf
    cpu.Y |> should equal 0x00uy
    StatusFlags.isSet cpu.P StatusFlags.Z |> should equal true

[<Fact>]
let ``TAX は A を X へ転送し N を反映`` () =
    let cpu = Execute.tax (ctx0 { CpuState.initial with A = 0x80uy }) (res 0us) |> cpuOf
    cpu.X |> should equal 0x80uy
    StatusFlags.isSet cpu.P StatusFlags.N |> should equal true

[<Fact>]
let ``STA はメモリへ A を書く`` () =
    let ctx = ctx0 { CpuState.initial with A = 0x77uy }
    match Execute.sta ctx (res 0x0020us) with
    | Ok c -> fst (Bus.read c.Bus 0x0020us) |> should equal 0x77uy
    | Error e -> failwithf "%A" e

[<Fact>]
let ``CLC はキャリーをクリア`` () =
    let cpu = Execute.clc (ctx0 { CpuState.initial with P = StatusFlags.C }) (res 0us) |> cpuOf
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal false

[<Fact>]
let ``SEC はキャリーをセット`` () =
    let cpu = Execute.sec (ctx0 CpuState.initial) (res 0us) |> cpuOf
    StatusFlags.isSet cpu.P StatusFlags.C |> should equal true

[<Fact>]
let ``CLV はオーバーフローをクリア`` () =
    let cpu = Execute.clv (ctx0 { CpuState.initial with P = StatusFlags.V }) (res 0us) |> cpuOf
    StatusFlags.isSet cpu.P StatusFlags.V |> should equal false

[<Fact>]
let ``TSX は SP を X へ転送し Z_N 更新`` () =
    let cpu = Execute.tsx (ctx0 { CpuState.initial with SP = 0x00uy }) (res 0us) |> cpuOf
    cpu.X |> should equal 0x00uy
    StatusFlags.isSet cpu.P StatusFlags.Z |> should equal true

[<Fact>]
let ``LDA_indirectY を step で通す(ページクロス+1サイクル)`` () =
    // ($10),Y: [$10]=0xFF,[$11]=0x02 → base=$02FF, Y=1 → $0300。[$0300]=0x42
    let bus = Bus.initial ()
    bus.Ram.[0] <- 0xB1uy // LDA ($10),Y
    bus.Ram.[1] <- 0x10uy
    bus.Ram.[0x10] <- 0xFFuy
    bus.Ram.[0x11] <- 0x02uy
    bus.Ram.[0x300] <- 0x42uy
    let ctx = { Cpu = { CpuState.initial with PC = 0us; Y = 0x01uy }; Bus = bus }

    match Cpu.step ctx with
    | Ok c ->
        c.Cpu.A |> should equal 0x42uy
        c.Cpu.Cycles |> should equal (7UL + 5UL + 1UL) // 初期7 + LDA indY基本5 + ページクロス1
    | Error e -> failwithf "%A" e
