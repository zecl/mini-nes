namespace MiniNes.Ppu

open MiniNes.Cartridge

// $2000-$2007 レジスタの read/write。Task 1 は第1部相当の最小（$2000/$2001/$2006/$2007/PPUSTATUS）。
// loopy 書き込み・ReadBuf・OAM は ch3-3/3-5/3-6 で拡張する。
module PpuRegisters =
    let private vramStep (ctrl: byte) : uint16 =
        if ctrl &&& PpuState.VramIncStep <> 0uy then 32us else 1us

    // PPU 駆動（runFrame/tick）が入ったので実 Status を返す（第1部＋Task1 の「常時 vblank」暫定は撤去）。
    // $2002 読みで VBlank フラグをクリア＋W ラッチをクリア（loopy の 2 回書き用）。
    let readStatus (ppu: PpuState) : byte * PpuState =
        ppu.Status, { ppu with Status = ppu.Status &&& ~~~PpuState.VBlankFlag; W = false }

    // $2000/$2001/$2006/$2007 の書き込み。Task 1 は暫定（$2006 を V に直接組む）。ch3-3 で loopy 正式化。
    let writeReg (ppu: PpuState) (cart: Cartridge) (reg: uint16) (value: byte) : PpuState =
        match reg &&& 0x2007us with
        | 0x2000us -> { ppu with Ctrl = value }
        | 0x2001us -> { ppu with Mask = value }
        | 0x2006us ->
            if not ppu.W then { ppu with V = (uint16 value <<< 8) ||| (ppu.V &&& 0x00FFus); W = true }
            else { ppu with V = (ppu.V &&& 0xFF00us) ||| uint16 value; W = false }
        | 0x2007us ->
            PpuMemory.write ppu cart ppu.V value
            { ppu with V = ppu.V + vramStep ppu.Ctrl }
        | _ -> ppu
