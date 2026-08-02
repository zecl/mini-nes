namespace MiniNes.Cpu

// ステータスレジスタ P の各ビットと、その操作ヘルパ。第1部では Cpu.fs 内に private で
// 持っていたが、命令が増える第2部では共通モジュールに切り出す（お手本の FsNes.Core と同流儀）。
module StatusFlags =
    [<Literal>]
    let C = 0x01uy // キャリー

    [<Literal>]
    let Z = 0x02uy // ゼロ

    [<Literal>]
    let I = 0x04uy // 割り込み禁止

    [<Literal>]
    let D = 0x08uy // BCD モード（NES では未使用）

    [<Literal>]
    let B = 0x10uy // ブレーク

    [<Literal>]
    let U = 0x20uy // 未使用（常に 1）

    [<Literal>]
    let V = 0x40uy // オーバーフロー

    [<Literal>]
    let N = 0x80uy // ネガティブ（符号ビット）

    let inline isSet (p: byte) (flag: byte) = p &&& flag <> 0uy
    let inline set (p: byte) (flag: byte) = p ||| flag
    // Fable JS: ~~~ が 32bit NOT になるため &&& 0xFF で閉じる（.NET では冗長＝no-op）
    let inline clear (p: byte) (flag: byte) = p &&& (~~~flag &&& 0xFFuy)
    let inline setIf (p: byte) (flag: byte) (cond: bool) = if cond then set p flag else clear p flag

// 6502 CPU のレジスタ状態。★不変レコード（第1部から継続）。第2部で Cycles を追加する
//   （nestest のログ末尾 CYC 列と突合するため）。
//   NMI/IRQ のペンディング等の割込配送用フィールドは、発火源（PPU の vblank）が要るため
//   第3部で足す＝第2部の時点では不要。
type CpuState =
    { A: byte
      X: byte
      Y: byte
      SP: byte
      PC: uint16
      P: byte
      Cycles: uint64 }

module CpuState =
    // 実機リセット相当（SP=$FD, P=U|I, 起動時に 7 サイクル消費済み）。
    // PC はリセットベクタ（$FFFC/$FFFD）で上書きする。
    let initial =
        { A = 0uy
          X = 0uy
          Y = 0uy
          SP = 0xFDuy
          PC = 0x0000us
          P = StatusFlags.U ||| StatusFlags.I
          Cycles = 7UL }
