namespace MiniNes.Ppu

open MiniNes.Cartridge

// $2000-$2007 レジスタの read/write。ch3-3 で loopy（V/T/X/W）正式版へ拡張した。
// $2000 の NT ビット→T、$2005/$2006 の 2 回書き→T/X/V、$2007 の ReadBuf 遅延と VRAM 増分を扱う。
module PpuRegisters =
    let private vramStep (ctrl: byte) : uint16 =
        if ctrl &&& PpuState.VramIncStep <> 0uy then 32us else 1us

    // $2000: Ctrl 更新＋T の NT ビット(bit10-11)を反映。
    // ★NMI-enable ビット(bit7)が 0→1 に遷移し、かつ既に VBlank 中なら即 NMI を arm する
    //   （レベルトリガの基本仕様）。0→1 遷移でのみ 1 回・毎書込ではない。
    let writeCtrl (ppu: PpuState) (value: byte) : PpuState =
        let armNmi =
            ppu.Ctrl &&& PpuState.NmiEnable = 0uy
            && value &&& PpuState.NmiEnable <> 0uy
            && ppu.Status &&& PpuState.VBlankFlag <> 0uy
        { ppu with
            Ctrl = value
            T = (ppu.T &&& 0xF3FFus) ||| (uint16 (value &&& 0x03uy) <<< 10)
            NmiPending = ppu.NmiPending || armNmi }

    let writeMask (ppu: PpuState) (value: byte) : PpuState = { ppu with Mask = value }

    // $2002 読み: 実 Status を返し vblank ビットを落とし W ラッチをクリア。
    let readStatus (ppu: PpuState) : byte * PpuState =
        // Fable JS: ~~~ を 0xFF で閉じる
        ppu.Status, { ppu with Status = ppu.Status &&& (~~~PpuState.VBlankFlag &&& 0xFFuy); W = false }

    // $2003: OamAddr のみ。
    let writeOamAddr (ppu: PpuState) (value: byte) : PpuState = { ppu with OamAddr = value }

    // $2004 読み: OamAddr が指す OAM バイトをそのまま返す（副作用なし）。
    let readOamData (ppu: PpuState) : byte = ppu.Oam.[int ppu.OamAddr]

    // $2004 書き: OAM へ書いて OamAddr を+1。
    let writeOamData (ppu: PpuState) (value: byte) : PpuState =
        // OAM 属性バイト(offset2)は bits2-4 が実機で常に 0 として読み戻る。
        let masked = if ppu.OamAddr &&& 0x03uy = 0x02uy then value &&& 0xE3uy else value
        ppu.Oam.[int ppu.OamAddr] <- masked
        // Fable JS: byte 加算 wrap（.NET では冗長＝no-op）
        { ppu with OamAddr = (ppu.OamAddr + 1uy) &&& 0xFFuy }

    // $2005: 1 回目=水平（coarseX→T[4:0], fineX→X）, 2 回目=垂直（coarseY→T[9:5], fineY→T[14:12]）。
    let writeScroll (ppu: PpuState) (value: byte) : PpuState =
        if not ppu.W then
            { ppu with T = (ppu.T &&& 0xFFE0us) ||| uint16 (value >>> 3); X = value &&& 0x07uy; W = true }
        else
            { ppu with
                T = (ppu.T &&& 0x8C1Fus) ||| (uint16 (value &&& 0x07uy) <<< 12) ||| (uint16 (value >>> 3) <<< 5)
                W = false }

    // $2006: 1 回目=上位 6bit（T[13:8], bit14 は 0）, 2 回目=下位（T[7:0]）→ V=T。
    let writePpuAddr (ppu: PpuState) (value: byte) : PpuState =
        if not ppu.W then { ppu with T = (ppu.T &&& 0x00FFus) ||| (uint16 (value &&& 0x3Fuy) <<< 8); W = true }
        else
            let t = (ppu.T &&& 0xFF00us) ||| uint16 value
            { ppu with T = t; V = t; W = false }

    // $2007 読み: パレット($3F00+)は即返＋ReadBuf に下敷き VRAM、通常 VRAM は 1 回遅延。
    let readData (ppu: PpuState) (cart: Cartridge) : byte * PpuState =
        let addr = ppu.V &&& 0x3FFFus
        // Fable JS: V 加算を 16bit に閉じる
        let v' = (ppu.V + vramStep ppu.Ctrl) &&& 0xFFFFus
        if addr >= 0x3F00us then
            (PpuMemory.read ppu cart addr, { ppu with V = v'; ReadBuf = PpuMemory.read ppu cart (addr &&& 0x2FFFus) })
        else
            (ppu.ReadBuf, { ppu with V = v'; ReadBuf = PpuMemory.read ppu cart addr })

    // $2007 書き: VRAM へ書いて V を増分。
    let writePpuData (ppu: PpuState) (cart: Cartridge) (value: byte) : PpuState =
        PpuMemory.write ppu cart (ppu.V &&& 0x3FFFus) value
        { ppu with V = (ppu.V + vramStep ppu.Ctrl) &&& 0xFFFFus }

    // レジスタ入口。$2000-$2007 を各 writer へ委譲。
    let writeReg (ppu: PpuState) (cart: Cartridge) (reg: uint16) (value: byte) : PpuState =
        match reg &&& 0x2007us with
        | 0x2000us -> writeCtrl ppu value
        | 0x2001us -> writeMask ppu value
        | 0x2003us -> writeOamAddr ppu value
        | 0x2004us -> writeOamData ppu value
        | 0x2005us -> writeScroll ppu value
        | 0x2006us -> writePpuAddr ppu value
        | 0x2007us -> writePpuData ppu cart value
        | _ -> ppu // $2002 は読み取り専用
