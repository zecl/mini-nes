// CPU から見えるメモリ空間（バス）。第1部を通して育てていく。
// ★RAM は可変配列（byte[]）で in-place 更新する＝ホットパスは可変で速度を確保。
//   一方 CPU のレジスタ（CpuState）は不変レコード。「小さな状態＝不変・大きなメモリ＝可変配列」
//   という 0-3 で説明した使い分け。
module MiniNes.Bus

// メモリ側の状態。型名は BusState（モジュール名 Bus と衝突しないように・模範解答と同じ流儀）。
type BusState = { Ram: byte[] } // $0000-$07FF（2KB）

let initial () = { Ram = Array.zeroCreate 0x800 }

// $0000-$1FFF は 2KB RAM の4回ミラー。それ以外は後続章で結線する。
let read (bus: BusState) (addr: uint16) : byte =
    if addr < 0x2000us then
        bus.Ram.[int (addr &&& 0x07FFus)]
    else
        0uy

// RAM は可変配列なので in-place で書き換える（新しい BusState を作らない）。
let write (bus: BusState) (addr: uint16) (value: byte) : unit =
    if addr < 0x2000us then
        bus.Ram.[int (addr &&& 0x07FFus)] <- value
