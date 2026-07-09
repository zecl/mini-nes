// 入力デモ ROM にボタンを注入して結果を PNG に出す（目視ゲート用）。
// 使い方: dotnet build src/MiniNes してから dotnet fsi run-input-demo.fsx
#r "src/MiniNes/bin/Debug/net10.0/MiniNes.dll"

open MiniNes.Machine
open System.IO

let here = __SOURCE_DIRECTORY__
let rom = File.ReadAllBytes(Path.Combine(here, "roms", "input-demo.nes"))
let outPath = Path.Combine(here, "input-demo.png")

// A+Start+Right を注入した状態で表示 ON まで回し、さらに数フレーム描く。
let mutable m = setButtons (loadRom rom) 0b10001001uy
let mutable frame = 0
while frame < 10 && (ppuMask m &&& 0x08uy) = 0uy do
    m <- runFrame m
    frame <- frame + 1
for _ in 1..3 do
    m <- runFrame m
savePng m outPath
printfn "入力デモ実行完了 → %s（期待: 'A..T...R' の並び）" outPath
