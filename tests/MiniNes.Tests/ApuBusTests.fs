module MiniNes.Tests.ApuBusTests

open Xunit
open FsUnit.Xunit
open MiniNes
open MiniNes.Apu

/// 合成 NROM（32KB PRG・CHR-RAM）を組む。プログラムと IRQ ハンドラ・ベクタを差し込む。
let private buildRom (program: byte[]) (irqHandler: byte[]) : byte[] =
    let header =
        [| 0x4Euy
           0x45uy
           0x53uy
           0x1Auy
           0x02uy
           0x00uy
           0x00uy
           0x00uy
           0x00uy
           0x00uy
           0x00uy
           0x00uy
           0x00uy
           0x00uy
           0x00uy
           0x00uy |]

    let prg = Array.zeroCreate 0x8000
    System.Array.Copy(program, 0, prg, 0x0000, program.Length) // $8000〜
    System.Array.Copy(irqHandler, 0, prg, 0x0100, irqHandler.Length) // $8100〜
    prg.[0x7FFA] <- 0x05uy
    prg.[0x7FFB] <- 0x81uy // NMI → $8105（自己ループ）
    prg.[0x7FFC] <- 0x00uy
    prg.[0x7FFD] <- 0x80uy // RESET → $8000
    prg.[0x7FFE] <- 0x00uy
    prg.[0x7FFF] <- 0x81uy // IRQ → $8100
    Array.append header prg

[<Fact>]
let ``$4015 読みはフレーム IRQ フラグをクリアする（副作用が新 Bus に乗る）`` () =
    let apu = { Apu.initial () with FrameIrq = true }
    let apu', v = Apu.readStatus apu
    v &&& 0x40uy |> should equal 0x40uy
    apu'.FrameIrq |> should equal false

[<Fact>]
let ``$4017 bit6=1（IRQ 抑制）書き込みはフレーム IRQ を即クリアする`` () =
    let apu = { Apu.initial () with FrameIrq = true }
    let apu' = Apu.writeRegister apu 0x4017us 0x40uy
    apu'.FrameIrq |> should equal false

[<Fact>]
let ``フレーム IRQ が実 6502 の IRQ ベクタ($FFFE)へ配送される`` () =
    // $8000: LDA #$00 / STA $4017（4step・IRQ 有効）/ CLI / JMP self
    let program =
        [| 0xA9uy; 0x00uy; 0x8Duy; 0x17uy; 0x40uy; 0x58uy; 0x4Cuy; 0x06uy; 0x80uy |]
    // $8100: LDA #$AA / STA $6000 / JMP self（RTI しない＝到達確認のみ）
    let irqHandler =
        [| 0xA9uy; 0xAAuy; 0x8Duy; 0x00uy; 0x60uy; 0x4Cuy; 0x05uy; 0x81uy |]

    let mutable m = Machine.loadRom (buildRom program irqHandler)

    for _ in 1..3 do
        m <- Machine.runFrame m // 3 フレーム ≈ 89,000 CPU サイクル ≫ Period4=29830

    let v, _ = Bus.read m.Bus 0x6000us
    v |> should equal 0xAAuy

[<Fact>]
let ``I フラグが立っていれば IRQ は配送されない`` () =
    // CLI しない版（リセット直後は I=1）: LDA #$00 / STA $4017 / JMP self
    let program =
        [| 0xA9uy; 0x00uy; 0x8Duy; 0x17uy; 0x40uy; 0x4Cuy; 0x05uy; 0x80uy |]

    let irqHandler =
        [| 0xA9uy; 0xAAuy; 0x8Duy; 0x00uy; 0x60uy; 0x4Cuy; 0x05uy; 0x81uy |]

    let mutable m = Machine.loadRom (buildRom program irqHandler)

    for _ in 1..3 do
        m <- Machine.runFrame m

    let v, _ = Bus.read m.Bus 0x6000us
    v |> should equal 0x00uy
