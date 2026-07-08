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
let initial = loadRom rom
// ★.fsx トップレベルは同名 let の再束縛（シャドーイング）を許さない（FS0037）ため、
//   段階ごとに別名を付ける（関数内ローカルなら再束縛可・トップレベル特有の制約）。
let afterInit = runUntilForever initial 100000 // init 実行（VRAM 構築・forever ループ到達）
// ★hello.nes は reset で vblank を複数回待ってから PPUMASK を書く（MachineTests と同じ理由）。
//   さらに、その書き込みは vblank 中に起きるため「表示 ON になったフレーム」自体はまだ
//   BG 無効のまま描画済み（黒/背景色一色）。表示 ON 確認後にもう 1 フレーム進めて初めて絵が出る。
let mutable m = afterInit
let mutable frame = 0
while frame < 10 && (ppuMask m &&& 0x08uy) = 0uy do
    m <- runFrame m
    frame <- frame + 1
m <- runFrame m // 表示 ON 後の 1 フレーム（この回で BG が実際に描かれる）
savePng m outPath

printfn "MiniNes 実行完了 → %s を出力" outPath
