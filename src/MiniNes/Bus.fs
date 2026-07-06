// CPU から見えるメモリ空間（バス）。第1部を通して育てていく。
// ★RAM は可変配列（byte[]）で in-place 更新する＝ホットパスは可変で速度を確保。
//   一方 CPU のレジスタ（CpuState）は不変レコード。「小さな状態＝不変・大きなメモリ＝可変配列」
//   という 0-3 で説明した使い分け。
module MiniNes.Bus

open MiniNes.Cartridge

// メモリ側の状態。型名は BusState（モジュール名 Bus と衝突しないように・模範解答と同じ流儀）。
type BusState =
    { Ram: byte[] // $0000-$07FF（2KB）
      Cart: Cartridge option } // $8000-$FFFF の PRG

let initial () = { Ram = Array.zeroCreate 0x800; Cart = None }

// $0000-$1FFF は 2KB RAM の4回ミラー。$8000-$FFFF はカセットの PRG。
// PRG が 16KB のときは $C000-$FFFF が $8000-$BFFF をミラーする（% Prg.Length で表現）。
let read (bus: BusState) (addr: uint16) : byte =
    if addr < 0x2000us then
        bus.Ram.[int (addr &&& 0x07FFus)]
    elif addr >= 0x8000us then
        match bus.Cart with
        | Some cart -> cart.Prg.[int (addr - 0x8000us) % cart.Prg.Length]
        | None -> 0uy
    else
        0uy

// RAM は可変配列なので in-place で書き換える（新しい BusState を作らない）。
let write (bus: BusState) (addr: uint16) (value: byte) : unit =
    if addr < 0x2000us then
        bus.Ram.[int (addr &&& 0x07FFus)] <- value
