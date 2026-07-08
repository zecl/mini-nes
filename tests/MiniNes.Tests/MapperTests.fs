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
