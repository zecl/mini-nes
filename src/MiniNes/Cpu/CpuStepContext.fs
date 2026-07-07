namespace MiniNes.Cpu

open MiniNes

// CPU レジスタ（CpuState）とメモリ側（BusState）を 1 つに束ねて、命令実行の各段で
// 順に受け渡す（スレッディングする）ための組。お手本の FsNes.Core と同型。
// 第1部の step は (cpu, bus) のタプルを手で持ち回していたが、束ねるとコードが読みやすくなる。
[<NoComparison; NoEquality>]
type CpuStepContext = { Cpu: CpuState; Bus: Bus.BusState }
