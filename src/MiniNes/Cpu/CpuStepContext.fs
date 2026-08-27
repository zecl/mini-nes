namespace MiniNes.Cpu

open MiniNes

// CPU レジスタ（CpuState）とメモリ側（BusState）を 1 つに束ねて、命令実行の各段で
// 順に受け渡す（スレッディングする）ための組。お手本の FsNes.Core も同じ 2 つを束ねる。
// 第1部の step は (cpu, bus) のタプルを手で持ち回していたが、束ねるとコードが読みやすくなる。
//
// お手本の実用版は、ここから先が違う（9 章）。Cpu / Bus が mutable で、番地の解決結果を
// 入れる器（Resolution）も持ち、ctx 自体を毎命令作らずに使い回す。速度を詰めた結果で、
// 教材の段階では要らない。
[<NoComparison; NoEquality>]
type CpuStepContext = { Cpu: CpuState; Bus: Bus.BusState }
