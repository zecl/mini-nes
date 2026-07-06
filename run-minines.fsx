// MiniNes（教材エミュ）を走らせて Hello, World! を PNG に出す最小ランナー。
// 使い方: dotnet build src/MiniNes してから dotnet fsi run-minines.fsx
// MiniNes は entry point 無しのライブラリゆえ、ここで loadRom→runUntilForever→savePng を呼ぶ。
//
// パスはこのスクリプトが置かれた場所（tutorial/）を基準にした相対指定。
// ROM 読み込み・PNG 出力は __SOURCE_DIRECTORY__ で anchor するのでカレントディレクトリに依存しない。
#r "src/MiniNes/bin/Debug/net10.0/MiniNes.dll"

open MiniNes.Machine
open System.IO

let here = __SOURCE_DIRECTORY__
let romPath = Path.Combine(here, "roms", "hello.nes")
let outPath = Path.Combine(here, "minines-hello.png")

let rom = File.ReadAllBytes romPath
let m = loadRom rom
runUntilForever m 100000 // forever ループ到達まで最大 10 万命令 step
savePng m outPath

printfn "MiniNes 実行完了 → %s を出力" outPath
