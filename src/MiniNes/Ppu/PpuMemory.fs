namespace MiniNes.Ppu

open MiniNes.Cartridge

// PPU の 16KB アドレス空間（$0000-$3FFF）への読み書き。可変クラス（Core PpuBus）ではなく
// 純粋関数で表す（第1部の「Cartridge を直接渡す・可変配列に in-place」流儀）。
//   $0000-$1FFF = パターンテーブル（CHR）
//   $2000-$2FFF = ネームテーブル 2KB + ミラー
//   $3F00-$3FFF = パレット 32B + ミラー
module PpuMemory =

    // ネームテーブルアドレス（$2000-$2FFF）→ VRAM 2KB の実インデックス。
    let private nametableIndex (mirror: NametableMirror) (addr: uint16) =
        let a = int (addr &&& 0x0FFFus)
        match mirror with
        | Horizontal -> if a < 0x800 then a &&& 0x3FF else 0x400 + (a &&& 0x3FF)
        | Vertical -> a &&& 0x7FF

    // パレットアドレス正規化。$3F10/$14/$18/$1C は $3F00/$04/$08/$0C のミラー。
    let private paletteIndex (addr: uint16) =
        let a = int (addr &&& 0x1Fus)
        if a &&& 0x13 = 0x10 then a &&& 0x0F else a

    // CHR インデックス（NROM はリニア）。
    let private chrIndex (cart: Cartridge) (a: uint16) = int a % cart.Chr.Length

    let read (ppu: PpuState) (cart: Cartridge) (addr: uint16) : byte =
        let a = addr &&& 0x3FFFus
        if a < 0x2000us then cart.Chr.[chrIndex cart a]
        elif a >= 0x3F00us then ppu.Palette.[paletteIndex a]
        else ppu.Vram.[nametableIndex cart.Mirror a]

    let write (ppu: PpuState) (cart: Cartridge) (addr: uint16) (value: byte) : unit =
        let a = addr &&& 0x3FFFus
        if a < 0x2000us then
            // CHR-RAM のみ書き込み可。CHR-ROM は無視。
            if cart.ChrIsRam then cart.Chr.[chrIndex cart a] <- value
        elif a >= 0x3F00us then ppu.Palette.[paletteIndex a] <- value
        else ppu.Vram.[nametableIndex cart.Mirror a] <- value
