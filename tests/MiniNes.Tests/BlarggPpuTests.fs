module MiniNes.Tests.BlarggPpuTests

open System.IO
open MiniNes.Tests.Support
open Xunit

let private romDir =
    Path.Combine(System.AppContext.BaseDirectory, "roms", "ppu")

// ROM 群ごとに Core の実テストと 1:1 で一致する判定方式を使う（BlarggRunner のコメント参照）:
// - ppu_vbl_nmi 系   : BlarggRunner.run（$6000 2 段階・seenRunning 必須）
// - blargg_ppu_2005 系: BlarggRunner.runUntilHaltScreen（PC hang→画面 "$01"）
// - sprite_hit 系    : BlarggRunner.runUntilHang（PC hang→画面 "PASSED"）
let private check (runner: string -> Result<unit, string>) (name: string) =
    let path = Path.Combine(romDir, name)
    // 第三者 ROM は同梱していない（roms/README.md）。置いていなければスキップする
    if not (File.Exists path) then
        ()
    else
        match runner path with
        | Ok () -> ()
        | Error msg -> failwith msg

// ── blargg_ppu_tests_2005（画面 result code "$01"）──
[<Fact>]
let ``blargg palette_ram が PASS`` () = check BlarggRunner.runUntilHaltScreen "palette_ram.nes"

[<Fact>]
let ``blargg vram_access が PASS`` () = check BlarggRunner.runUntilHaltScreen "vram_access.nes"

[<Fact>]
let ``blargg sprite_ram が PASS`` () = check BlarggRunner.runUntilHaltScreen "sprite_ram.nes"

// ── ppu_vbl_nmi（$6000 2 段階プロトコル）──
[<Fact>]
let ``ppu_vbl_nmi 01-vbl_basics が PASS`` () = check BlarggRunner.run "01-vbl_basics.nes"

[<Fact>]
let ``ppu_vbl_nmi 04-nmi_control が PASS`` () = check BlarggRunner.run "04-nmi_control.nes"

// 09-even_odd_frames は保留4のうち実測で PASS したため curated に採用（odd フレーム末尾 1 ドット skip）。
[<Fact>]
let ``ppu_vbl_nmi 09-even_odd_frames が PASS`` () = check BlarggRunner.run "09-even_odd_frames.nes"

// ── sprite_hit 基本サブ 01〜08（画面 "PASSED"）──
[<Fact>]
let ``sprite_hit 01.basics が PASS`` () = check BlarggRunner.runUntilHang "01.basics.nes"

[<Fact>]
let ``sprite_hit 02.alignment が PASS`` () = check BlarggRunner.runUntilHang "02.alignment.nes"

[<Fact>]
let ``sprite_hit 03.corners が PASS`` () = check BlarggRunner.runUntilHang "03.corners.nes"

[<Fact>]
let ``sprite_hit 04.flip が PASS`` () = check BlarggRunner.runUntilHang "04.flip.nes"

[<Fact>]
let ``sprite_hit 05.left_clip が PASS`` () = check BlarggRunner.runUntilHang "05.left_clip.nes"

[<Fact>]
let ``sprite_hit 06.right_edge が PASS`` () = check BlarggRunner.runUntilHang "06.right_edge.nes"

// 07.screen_bottom は gap（下記）。sprite 0 hit の空間判定は Core と同一で正しいが、
// 底辺スキャンラインでの hit のドット単位タイミングを要求し、MiniNes の cycle 256 一括
// 描画（範囲 A）では出せない＝gap 送り（acceptance ノート参照）。テストを書かない。

[<Fact>]
let ``sprite_hit 08.double_height が PASS`` () = check BlarggRunner.runUntilHang "08.double_height.nes"

// 11.edge_timing は保留4のうち実測で PASS したため curated に採用。
[<Fact>]
let ``sprite_hit 11.edge_timing が PASS`` () = check BlarggRunner.runUntilHang "11.edge_timing.nes"
