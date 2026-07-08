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
