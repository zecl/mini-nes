module MiniNes.Tests.PpuLoopyTests

open MiniNes.Ppu
open MiniNes.Cartridge
open FsUnit.Xunit
open Xunit

let private cart () : Cartridge =
    { Prg = Array.zeroCreate 0x8000; Chr = Array.zeroCreate 0x2000; Mapper = 0; Mirror = Horizontal; ChrIsRam = true }

[<Fact>]
let ``$2000 書き込みで T の NT ビット(bit10-11)が更新される`` () =
    let ppu = PpuRegisters.writeCtrl (Ppu.create ()) 0x03uy // NT=3
    ppu.T &&& 0x0C00us |> should equal 0x0C00us

[<Fact>]
let ``$2005 二回書きで T の coarse/fine と X が決まる`` () =
    let ppu = Ppu.create ()
    let ppu = PpuRegisters.writeScroll ppu 0x7Duy // X: coarseX=15, fineX=5
    let ppu = PpuRegisters.writeScroll ppu 0x5Euy // Y: coarseY=11, fineY=6
    ppu.X |> should equal 0x05uy
    ppu.W |> should equal false

[<Fact>]
let ``$2006 二回書きで V=T になる`` () =
    let ppu = Ppu.create ()
    let ppu = PpuRegisters.writePpuAddr ppu 0x21uy // 上位（$21xx）
    let ppu = PpuRegisters.writePpuAddr ppu 0x08uy // 下位 → $2108
    ppu.V |> should equal 0x2108us

[<Fact>]
let ``incrementCoarseX は 31 で 0 に戻し NT 水平を切り替える`` () =
    // coarseX=31（下位5bit=0x1F）→ 0 かつ NT bit10 反転（^0x0400）
    PpuBackground.incrementCoarseX 0x001Fus |> should equal 0x0400us

[<Fact>]
let ``$2007 読みは 1 回遅延（ReadBuf）`` () =
    let c = cart ()
    let ppu = Ppu.create ()
    // VRAM[$2000]=0x55 を書く（$2006→$2000, $2007 書き）。
    let ppu = PpuRegisters.writePpuAddr ppu 0x20uy
    let ppu = PpuRegisters.writePpuAddr ppu 0x00uy
    let ppu = PpuRegisters.writePpuData ppu c 0x55uy
    // 再度 $2000 を指して読む。1 回目は旧 ReadBuf（0）、2 回目に 0x55。
    let ppu = PpuRegisters.writePpuAddr ppu 0x20uy
    let ppu = PpuRegisters.writePpuAddr ppu 0x00uy
    let v1, ppu = PpuRegisters.readData ppu c
    let v2, _ = PpuRegisters.readData ppu c
    v1 |> should equal 0x00uy
    v2 |> should equal 0x55uy
