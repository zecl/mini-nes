module MiniNes.Tests.InterruptTests

open MiniNes
open MiniNes.Cpu
open MiniNes.Cartridge
open FsUnit.Xunit
open Xunit

// $FFFA/$FFFB に NMI ベクタを仕込んだ最小 NROM。PRG 32KB。
let private cartWithNmiVector (vec: uint16) : Cartridge =
    let prg = Array.zeroCreate 0x8000
    prg.[0x7FFA] <- byte vec // $FFFA
    prg.[0x7FFB] <- byte (vec >>> 8) // $FFFB
    { Prg = prg; Chr = Array.zeroCreate 0x2000; Mapper = 0; Mirror = Horizontal; ChrIsRam = true }

[<Fact>]
let ``serviceNmi は PC/P を退避し $FFFA へジャンプする`` () =
    let bus = { Bus.initial () with Cart = Some(cartWithNmiVector 0x9000us); Ppu = Some(Ppu.Ppu.create ()) }
    let cpu = { CpuState.initial with PC = 0x8123us; SP = 0xFDuy }
    let ctx = { Cpu = cpu; Bus = bus }
    let ctx' = Interrupt.serviceNmi ctx
    ctx'.Cpu.PC |> should equal 0x9000us // ベクタへ
    ctx'.Cpu.SP |> should equal 0xFAuy // 3 バイト push（PCH/PCL/P）
    // スタックに PCH=0x81, PCL=0x23 が積まれている（$0100+SP）
    ctx'.Bus.Ram.[0x01FD] |> should equal 0x81uy
    ctx'.Bus.Ram.[0x01FC] |> should equal 0x23uy
    StatusFlags.isSet ctx'.Cpu.P StatusFlags.I |> should equal true

[<Fact>]
let ``runFrame で vblank が立ち NMI ハンドラが走る`` () =
    // NMI ハンドラ($9000)は $10 番地(RAM)に $42 を書く。リセットは NMI 有効化して無限ループ。
    let prg = Array.zeroCreate 0x8000
    // リセット $8000: LDA #$80 / STA $2000 (NMI有効) / JMP $8005(自分) ...簡略に無限ループ
    // NMI $9000: LDA #$42 / STA $0010 / RTI
    let reset = 0x8000
    prg.[reset - 0x8000] <- 0xA9uy; prg.[reset - 0x8000 + 1] <- 0x80uy      // LDA #$80
    prg.[reset - 0x8000 + 2] <- 0x8Duy; prg.[reset - 0x8000 + 3] <- 0x00uy; prg.[reset - 0x8000 + 4] <- 0x20uy // STA $2000
    prg.[reset - 0x8000 + 5] <- 0x4Cuy; prg.[reset - 0x8000 + 6] <- 0x05uy; prg.[reset - 0x8000 + 7] <- 0x80uy // JMP $8005
    let nmi = 0x9000
    prg.[nmi - 0x8000] <- 0xA9uy; prg.[nmi - 0x8000 + 1] <- 0x42uy          // LDA #$42
    prg.[nmi - 0x8000 + 2] <- 0x85uy; prg.[nmi - 0x8000 + 3] <- 0x10uy      // STA $10
    prg.[nmi - 0x8000 + 4] <- 0x40uy                                        // RTI
    prg.[0x7FFA] <- 0x00uy; prg.[0x7FFB] <- 0x90uy // NMI ベクタ $9000
    prg.[0x7FFC] <- 0x00uy; prg.[0x7FFD] <- 0x80uy // リセットベクタ $8000
    let rom = Array.append [| 0x4Euy;0x45uy;0x53uy;0x1Auy; 0x02uy;0x01uy;0x00uy;0x00uy; 0uy;0uy;0uy;0uy;0uy;0uy;0uy;0uy |] (Array.append prg (Array.zeroCreate 0x2000))
    let m = Machine.loadRom rom
    let m = Machine.runFrame m
    m.Bus.Ram.[0x10] |> should equal 0x42uy // NMI ハンドラが走った証拠
