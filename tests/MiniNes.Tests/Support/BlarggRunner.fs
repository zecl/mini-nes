module MiniNes.Tests.Support.BlarggRunner

open System
open System.IO
open MiniNes

// blargg テスト ROM は結果の報告方式が世代ごとに違う。ROM 群ごとに Core の実テストと 1:1 で
// 一致する判定方式を使う（推測でなく Core の実対応が正典）:
//   - ppu_vbl_nmi 系   : $6000 に状態（0x80=実行中 / 完了時に結果コード・0=PASS）を書く 2 段階プロトコル。
//   - sprite_hit 系    : $6000 を使わず、テスト名と "PASSED"/"FAILED" を【画面】に描いて無限ループへ落ちる。
//   - blargg_ppu_2005 系: $6000 を使わず、result code "$01"（全通過）を【画面】に描いて無限ループへ落ちる。
// ★偽 green 厳禁: default 値（未書込の $6000=0 / 空ネームテーブル）を絶対 Pass 扱いしない。
//   $6000 系は seenRunning を必須にし、画面系は pass マーカーの【実在】を要求する。

let private readByte (m: Machine.Machine) (addr: uint16) : byte =
    let v, _ = Bus.read m.Bus addr
    v

let private readText (m: Machine.Machine) : string =
    let sb = System.Text.StringBuilder()
    let mutable i = 0x6004us
    let mutable c = readByte m i
    while c <> 0uy && i < 0x7000us do
        sb.Append(char c) |> ignore
        i <- i + 1us
        c <- readByte m i
    sb.ToString()

/// ROM を実行し PASS 判定する（$6000 2 段階プロトコル・ppu_vbl_nmi 系）。
/// ★2 段階: (1) $6000=0x80 を一度観測（起動確認）→ (2) 0x80 から変化するまで待つ（完了）。
/// 起動を観測できなければ PASS にしない（偽陽性防止）。
let run (romPath: string) : Result<unit, string> =
    let rom = File.ReadAllBytes(romPath)
    let mutable m = Machine.loadRom rom
    let status (m: Machine.Machine) = readByte m 0x6000us
    let mutable seenRunning = false
    let mutable f = 0
    // seenRunning になり、かつ完了（status<>0x80）になるまで回す。上限 600 フレーム（~10 秒相当）。
    while f < 600 && not (seenRunning && status m <> 0x80uy) do
        if status m = 0x80uy then seenRunning <- true
        m <- Machine.runFrame m
        f <- f + 1
    let s = status m
    if not seenRunning then
        Error "テスト ROM が起動しなかった（$6000 が一度も 0x80 にならない＝PRG-RAM 未配線か駆動ループ不正）"
    elif s = 0uy then Ok ()
    else Error(sprintf "status=$%02X: %s" s (readText m))

// PC が一定値で連続 hangThreshold step 変化しなければ「無限ループへ落ちた（完了）」とみなし、
// ネームテーブル $2000-$23BF（30 行 × 32 列）をデコードした画面文字列を返す。
// console 系 ROM はタイル番号＝ASCII コードで書くため、印字可能域はそのまま文字にできる。
let private runUntilHaltDecodeScreen (romPath: string) : bool * string =
    let rom = File.ReadAllBytes(romPath)
    let mutable m = Machine.loadRom rom
    let mutable steps = 0
    let mutable lastPc = 0xFFFFus
    let mutable samePc = 0
    let maxSteps = 8_000_000
    let hangThreshold = 3000
    while steps < maxSteps && samePc < hangThreshold do
        m <- Machine.step m
        let pc = m.Cpu.PC
        if pc = lastPc then samePc <- samePc + 1
        else
            samePc <- 0
            lastPc <- pc
        steps <- steps + 1
    let hangDetected = samePc >= hangThreshold
    let cart = match m.Bus.Cart with Some c -> c | None -> failwith "Cart が無い"
    let ppu = match m.Bus.Ppu with Some p -> p | None -> failwith "Ppu が無い"
    let sb = System.Text.StringBuilder()
    for row in 0..29 do
        for col in 0..31 do
            let tile = Ppu.PpuMemory.read ppu cart (0x2000us + uint16 (row * 32 + col))
            let c = if tile >= 0x20uy && tile < 0x7Fuy then char tile else ' '
            sb.Append(c) |> ignore
        sb.Append('\n') |> ignore
    hangDetected, sb.ToString()

let private containsCI (screen: string) (word: string) =
    screen.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0

/// sprite_hit 系: PC 自己ループ（完了）検出後に画面へ "PASSED" が出ることを確認する。
/// ★sprite_hit は結果を $6000 でなく画面テキストで報告する（$6000 は未書込＝0 のまま）。
/// 偽 green 防止: "PASSED" の実在を要求し、"FAILED"/"ERROR" があれば FAIL 扱い。
let runUntilHang (romPath: string) : Result<unit, string> =
    let hangDetected, screen = runUntilHaltDecodeScreen romPath
    if not hangDetected then
        Error "無限ループ（完了）に到達しない＝テストが走り切っていない（timeout）"
    elif containsCI screen "FAILED" || containsCI screen "ERROR" then
        Error(sprintf "画面に FAILED/ERROR＝テスト失敗。画面:\n%s" screen)
    elif containsCI screen "PASSED" then
        Ok()
    else
        Error(sprintf "画面に \"PASSED\" マーカーが無い＝完了信号未確認（偽 green 防止）。画面:\n%s" screen)

/// blargg_ppu_tests_2005 系: PC 自己ループ検出後に画面へ result code "$01"（全通過）が
/// 出ることを確認する。偽 green 防止: "$01" の実在を要求（error 無しでは PASS にしない）。
let runUntilHaltScreen (romPath: string) : Result<unit, string> =
    let hangDetected, screen = runUntilHaltDecodeScreen romPath
    if not hangDetected then
        Error "無限ループ（完了）に到達しない＝テストが走り切っていない（timeout）"
    elif screen.Contains("$01") then
        Ok()
    else
        Error(sprintf "画面に result code \"$01\"（全通過）が無い＝FAIL。画面:\n%s" screen)
