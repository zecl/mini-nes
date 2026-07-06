// CPU から見えるメモリ空間（バス）。第1部を通して育てていく。
// ★RAM は可変配列（byte[]）で in-place 更新する＝ホットパスは可変で速度を確保。
//   一方 CPU のレジスタ（CpuState）・PPU（PpuState）は不変レコード。
//   「小さな状態＝不変・大きなメモリ＝可変配列」（0-3 の使い分け）。
module MiniNes.Bus

open MiniNes.Cartridge

// メモリ側の状態。型名は BusState（モジュール名 Bus と衝突しないように・模範解答と同じ流儀）。
type BusState =
    { Ram: byte[] // $0000-$07FF（2KB・可変配列）
      Cart: Cartridge option // $8000-$FFFF の PRG
      Ppu: Ppu.PpuState option } // $2000-$3FFF の PPU レジスタ

let initial () =
    { Ram = Array.zeroCreate 0x800
      Cart = None
      Ppu = None }

/// メモリ読み。★（値, 新しい BusState）を返す。
/// $2002（PPUSTATUS）読みは PPU のアドレスラッチをリセットする【副作用】があるため、
/// 値だけでなく変化後の Bus も返す＝副作用を型で見える化する（不変設計の正直さ・0-3 の実演）。
let read (bus: BusState) (addr: uint16) : byte * BusState =
    if addr < 0x2000us then
        bus.Ram.[int (addr &&& 0x07FFus)], bus
    elif addr < 0x4000us then
        // 最小版で読めるのは $2002 のみ扱う（8 バイト周期でミラー）。
        if (addr &&& 0x0007us) = 0x0002us then
            match bus.Ppu with
            | Some p ->
                let v, p' = Ppu.readStatus p
                v, { bus with Ppu = Some p' }
            | None -> 0uy, bus
        else
            0uy, bus
    elif addr >= 0x8000us then
        match bus.Cart with
        | Some cart -> cart.Prg.[int (addr - 0x8000us) % cart.Prg.Length], bus
        | None -> 0uy, bus
    else
        0uy, bus

/// メモリ書き。★新しい BusState を返す。RAM は可変配列を in-place 更新するだけなので Bus は
/// そのまま、PPU レジスタ書き込みは新しい PpuState に差し替えた Bus を返す。
let write (bus: BusState) (addr: uint16) (value: byte) : BusState =
    if addr < 0x2000us then
        bus.Ram.[int (addr &&& 0x07FFus)] <- value
        bus
    elif addr < 0x4000us then
        match bus.Ppu with
        | Some p -> { bus with Ppu = Some(Ppu.writeReg p (0x2000us ||| (addr &&& 0x0007us)) value) }
        | None -> bus
    else
        bus
