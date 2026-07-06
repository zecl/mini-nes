module MiniNes.Tests.PpuTests

open MiniNes
open FsUnit.Xunit
open Xunit

[<Fact>]
let ``PPUADDR2回書きでVRAMに書ける`` () =
    let ppu = Ppu.initial ()
    let ppu = Ppu.writeReg ppu 0x2006us 0x20uy // 上位
    let ppu = Ppu.writeReg ppu 0x2006us 0x00uy // 下位 → $2000
    let ppu = Ppu.writeReg ppu 0x2007us 0x41uy // 'A' タイル番号
    ppu.Vram.[0] |> should equal 0x41uy

[<Fact>]
let ``PPUDATA書き込みでアドレスが自動インクリメント`` () =
    let ppu = Ppu.initial ()
    let ppu = Ppu.writeReg ppu 0x2006us 0x20uy
    let ppu = Ppu.writeReg ppu 0x2006us 0x00uy
    let ppu = Ppu.writeReg ppu 0x2007us 0x01uy
    let ppu = Ppu.writeReg ppu 0x2007us 0x02uy
    ppu.Vram.[1] |> should equal 0x02uy

[<Fact>]
let ``PPUSTATUS読みでアドレスラッチがリセットされる`` () =
    let ppu = Ppu.initial ()
    let ppu = Ppu.writeReg ppu 0x2006us 0x20uy
    // ★readStatus は（値, 新PPU）を返す。値は捨て、ラッチがリセットされた新 PPU を受ける。
    let _, ppu = Ppu.readStatus ppu
    let ppu = Ppu.writeReg ppu 0x2006us 0x24uy // ラッチ戻ったので次は上位扱い
    let ppu = Ppu.writeReg ppu 0x2006us 0x00uy
    let ppu = Ppu.writeReg ppu 0x2007us 0x99uy
    ppu.Vram.[0x400] |> should equal 0x99uy // $2400 → VRAM 2KB 内オフセット
