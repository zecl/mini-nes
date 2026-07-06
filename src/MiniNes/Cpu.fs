// MiniNes の CPU モジュール。第1部を通して育てていく。
module MiniNes.Cpu

// 6502 CPU のレジスタ状態。★不変レコード（mutable なし）。
//   命令を実行するたびに「新しい CpuState を作って返す」＝どの時点の状態も書き換わらず残る
//   ＝決定論的でスナップショットが取れる（0-3 で F# の推しとして挙げた不変性の実演）。
//   メモリ（RAM）はここには持たず、Bus 側に可変配列で置く（0-3 の「ホットパスは可変」）。
type CpuState =
    { A: byte
      X: byte
      Y: byte
      SP: byte
      PC: uint16
      P: byte }

let initial () =
    { A = 0uy
      X = 0uy
      Y = 0uy
      SP = 0xFDuy
      PC = 0us
      P = 0x24uy }
