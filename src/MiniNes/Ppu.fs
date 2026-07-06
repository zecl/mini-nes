// PPU（最小）。背景 1 枚だけを描く。スクロール・スプライト・タイミングは第2部で足す。
module MiniNes.Ppu

open MiniNes.Cartridge

// PPU の状態（最小）。★不変レコード。レジスタ類は不変・毎更新で新しい PpuState を作る。
//   Vram/Palette は可変配列で、コピー（{ ppu with ... }）しても参照を共有する＝中身は in-place。
//   「小さなレジスタ状態=不変・大きなメモリ=可変配列」（0-3 の使い分け）を PPU でも貫く。
type PpuState =
    { Vram: byte[] // ネームテーブル 2KB（可変配列）
      Palette: byte[] // パレット 32 バイト（可変配列）
      AddrLatch: bool // $2006 の上位/下位トグル（false=次は上位）
      Addr: uint16 // VRAM アドレス
      Ctrl: byte // $2000
      Mask: byte // $2001
      Status: byte } // $2002

let initial () =
    { Vram = Array.zeroCreate 0x800
      Palette = Array.zeroCreate 32
      AddrLatch = false
      Addr = 0us
      Ctrl = 0uy
      Mask = 0uy
      Status = 0uy }

// VRAM アドレス（$2000-$3FFF）への書き込み先を振り分ける。可変配列を in-place 更新する
// （新しい PpuState は作らない＝ホットパスは可変）。
// $2000-$2FFF = ネームテーブル 2KB（& 0x7FF でミラー）、$3F00-$3FFF = パレット 32 バイト。
let private vramWrite (ppu: PpuState) (addr: uint16) (value: byte) =
    let a = addr &&& 0x3FFFus
    if a >= 0x3F00us then ppu.Palette.[int (a - 0x3F00us) &&& 0x1F] <- value
    else ppu.Vram.[int (a - 0x2000us) &&& 0x7FF] <- value

/// PPU レジスタ書き込み（$2000/$2001/$2006/$2007）。★【新しい PpuState】を返す。
/// レジスタ（Ctrl/Mask/Addr/AddrLatch）は不変ゆえ { ppu with ... } で作り直し、
/// Vram/Palette への書き込みは可変配列で in-place。その他レジスタは最小版では無視。
let writeReg (ppu: PpuState) (reg: uint16) (value: byte) : PpuState =
    match reg &&& 0x2007us with
    | 0x2000us -> { ppu with Ctrl = value }
    | 0x2001us -> { ppu with Mask = value }
    | 0x2006us ->
        // 2 回書きで 16bit アドレスを作る（1 回目=上位・2 回目=下位）。
        if not ppu.AddrLatch then
            { ppu with
                Addr = (uint16 value <<< 8) ||| (ppu.Addr &&& 0x00FFus)
                AddrLatch = true }
        else
            { ppu with
                Addr = (ppu.Addr &&& 0xFF00us) ||| uint16 value
                AddrLatch = false }
    | 0x2007us ->
        vramWrite ppu ppu.Addr value
        // 自動インクリメント（PPUCTRL bit2=0 で +1、=1 で +32）。
        let inc = if ppu.Ctrl &&& 0x04uy <> 0uy then 32us else 1us
        { ppu with Addr = ppu.Addr + inc }
    | _ -> ppu // $2003/$2004/$2005 等は最小版では無視（状態は変わらない）

/// PPUSTATUS 読み。★（値, 新しい PpuState）を返す。$2002 を読むとアドレスラッチが
/// リセットされる【副作用】があるので、値だけでなく変化後の PPU 状態も返す＝副作用を型で明示。
/// ★最小版はタイミングが無いため常に vblank ビット(bit7)を立てて返す（hello.asm の待ちループが抜ける）。
let readStatus (ppu: PpuState) : byte * PpuState =
    (ppu.Status ||| 0x80uy), { ppu with AddrLatch = false }

// NES 色（パレット RAM の値）→ RGB。第1部では $0f=黒 / $30=白 の 2 色で十分。
let private nesColorToRgb (nes: byte) : byte * byte * byte =
    match nes &&& 0x3Fuy with
    | 0x30uy -> (0xFCuy, 0xFCuy, 0xFCuy) // 白
    | 0x0Fuy
    | 0x0Duy
    | 0x1Duy
    | 0x2Duy
    | 0x3Duy -> (0uy, 0uy, 0uy) // 黒系
    | _ -> (0x80uy, 0x80uy, 0x80uy) // その他は灰（第2部で本物のパレットへ）

/// ネームテーブル $2000 の 32x30 タイルを CHR パターン＋パレットで 256x240 の RGBA に展開する。
/// 属性テーブルは単一パレット固定（背景パレット 0）。スクロールは扱わない（最小版）。純粋な読み取り。
let renderBackground (ppu: PpuState) (cart: Cartridge) : byte[] =
    let out = Array.zeroCreate<byte> (256 * 240 * 4)
    let patBase = if ppu.Ctrl &&& 0x10uy <> 0uy then 0x1000 else 0x0000

    for tileRow in 0..29 do
        for tileCol in 0..31 do
            let tile = int ppu.Vram.[(tileRow * 32 + tileCol) &&& 0x7FF]
            let tileOff = patBase + tile * 16

            for py in 0..7 do
                let lo = cart.Chr.[tileOff + py]
                let hi = cart.Chr.[tileOff + py + 8]

                for px in 0..7 do
                    let bit = 7 - px
                    let colorIdx =
                        int ((lo >>> bit) &&& 1uy) ||| (int ((hi >>> bit) &&& 1uy) <<< 1)

                    let r, g, b = nesColorToRgb ppu.Palette.[colorIdx]
                    let o = ((tileRow * 8 + py) * 256 + (tileCol * 8 + px)) * 4
                    out.[o] <- r
                    out.[o + 1] <- g
                    out.[o + 2] <- b
                    out.[o + 3] <- 0xFFuy

    out
