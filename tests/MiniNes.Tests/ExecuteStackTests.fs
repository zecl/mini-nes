module MiniNes.Tests.ExecuteStackTests

open Xunit
open FsUnit.Xunit
open MiniNes
open MiniNes.Cpu

let private prog (bytes: (int * byte) list) (cpu: CpuState) : CpuStepContext =
    let bus = Bus.initial ()
    bytes |> List.iter (fun (i, b) -> bus.Ram.[i] <- b)
    { Cpu = cpu; Bus = bus }

let private stepOk ctx =
    match Cpu.step ctx with
    | Ok c -> c
    | Error e -> failwithf "%A" e

[<Fact>]
let ``JSR と RTS は戻り先を往復する`` () =
    // PC=0: JSR $0010（$20 $10 $00）。$0010: RTS（$60）。
    let ctx =
        prog [ (0, 0x20uy); (1, 0x10uy); (2, 0x00uy); (0x10, 0x60uy) ] { CpuState.initial with PC = 0us }

    let afterJsr = stepOk ctx
    afterJsr.Cpu.PC |> should equal 0x0010us // サブルーチンへ
    let afterRts = stepOk afterJsr
    afterRts.Cpu.PC |> should equal 0x0003us // JSR の次命令へ戻る

[<Fact>]
let ``PHA と PLA は A を退避・復元する`` () =
    // PC=0: PHA（$48）→ A を書き換え → PLA（$68）で復元
    let ctx = prog [ (0, 0x48uy); (1, 0x68uy) ] { CpuState.initial with PC = 0us; A = 0x42uy }
    let afterPha = stepOk ctx
    let afterPha = { afterPha with Cpu = { afterPha.Cpu with A = 0x00uy } } // A を潰す
    let afterPla = stepOk afterPha
    afterPla.Cpu.A |> should equal 0x42uy

[<Fact>]
let ``PHP は B_U を立てて push_ PLP は B 無視 U 立てで復元`` () =
    // PHP で P|B|U を積み、PLP で戻す。SP 往復とフラグ癖を確認。
    let ctx = prog [ (0, 0x08uy); (1, 0x28uy) ] { CpuState.initial with PC = 0us; P = StatusFlags.C }
    let afterPhp = stepOk ctx
    // スタックに積まれた値は P|B|U（$01FD に積まれる。SP は 0xFD→0xFC）。
    fst (Bus.read afterPhp.Bus 0x01FDus)
    |> should equal (StatusFlags.C ||| StatusFlags.B ||| StatusFlags.U)
    let afterPlp = stepOk afterPhp
    // 復元後は U 立て・B 無視。C は保たれる。
    StatusFlags.isSet afterPlp.Cpu.P StatusFlags.C |> should equal true
    StatusFlags.isSet afterPlp.Cpu.P StatusFlags.U |> should equal true
    StatusFlags.isSet afterPlp.Cpu.P StatusFlags.B |> should equal false

[<Fact>]
let ``BRK は PC_2 と P_B を積み I をセットする`` () =
    // PC=0: BRK（$00）。Immediate 扱いで step が PC を +2 する。カート無しゆえベクタ=0。
    let ctx = prog [ (0, 0x00uy) ] { CpuState.initial with PC = 0us; P = StatusFlags.U }
    let after = stepOk ctx
    // SP は 3 減る（PC hi/lo + P）。0xFD → 0xFA。
    after.Cpu.SP |> should equal 0xFAuy
    // I がセットされる。
    StatusFlags.isSet after.Cpu.P StatusFlags.I |> should equal true
    // 積まれた PC は +2（$01FD=hi=0x00, $01FC=lo=0x02）。
    fst (Bus.read after.Bus 0x01FCus) |> should equal 0x02uy
    // 積まれた P は B|U 立ち。
    StatusFlags.isSet (fst (Bus.read after.Bus 0x01FBus)) StatusFlags.B |> should equal true

[<Fact>]
let ``RTI は P_B無視U立て_ と PC を復元する`` () =
    // スタックに P（$01FB）・PC lo（$01FC）・PC hi（$01FD）を仕込み、SP=0xFA で RTI（$40）。
    let ctx =
        prog
            [ (0, 0x40uy); (0x1FB, StatusFlags.C ||| StatusFlags.B); (0x1FC, 0x34uy); (0x1FD, 0x12uy) ]
            { CpuState.initial with PC = 0us; SP = 0xFAuy }

    let after = stepOk ctx
    after.Cpu.PC |> should equal 0x1234us // PC 復元
    StatusFlags.isSet after.Cpu.P StatusFlags.C |> should equal true // C 復元
    StatusFlags.isSet after.Cpu.P StatusFlags.B |> should equal false // B 無視
    StatusFlags.isSet after.Cpu.P StatusFlags.U |> should equal true // U 立て
