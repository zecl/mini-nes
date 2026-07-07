namespace MiniNes.Cpu

// CPU 実行時のエラー。第1部は未実装 opcode を failwithf で落としていたが、第2部では
// F# の Result で表現する（お手本の FsNes.Core と同流儀・例外でなく値でエラーを運ぶ）。
type CpuError =
    | InvalidOpcode of byte
    | BusReadError of uint16
    | BusWriteError of uint16
