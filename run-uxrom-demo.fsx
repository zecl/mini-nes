// UxROM demo ROM を走らせてバンク切替結果を PNG に出す（目視ゲート用）。
// 使い方: dotnet build src/MiniNes してから dotnet fsi run-uxrom-demo.fsx
#r "src/MiniNes/bin/Debug/net10.0/MiniNes.dll"

open MiniNes.Machine
open System.IO

let here = __SOURCE_DIRECTORY__
let rom = File.ReadAllBytes(Path.Combine(here, "roms", "uxrom-demo.nes"))
let outPath = Path.Combine(here, "uxrom-demo.png")

// reset は vblank を数回待ってから NT を書くので表示 ON まで回し、表示 ON 後にもう 1 フレーム描く。
let mutable m = loadRom rom
let mutable frame = 0
while frame < 10 && (ppuMask m &&& 0x08uy) = 0uy do
    m <- runFrame m
    frame <- frame + 1
m <- runFrame m // 表示 ON 後の 1 フレーム（この回で BG が描かれる）
savePng m outPath
printfn "UxROM demo 実行完了 → %s を出力" outPath
