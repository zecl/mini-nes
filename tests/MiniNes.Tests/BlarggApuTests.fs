module MiniNes.Tests.BlarggApuTests

open System.IO
open MiniNes.Tests.Support
open Xunit

let private romDir =
    Path.Combine(System.AppContext.BaseDirectory, "roms", "apu")

// apu_test は $6000 2 段階プロトコル（seenRunning 必須）ゆえ BlarggRunner.run を使う。
let private check (name: string) =
    let path = Path.Combine(romDir, name)
    // 第三者 ROM は同梱していない（roms/README.md）。置いていなければスキップする
    if not (File.Exists path) then
        ()
    else
        match BlarggRunner.run path with
        | Ok () -> ()
        | Error msg -> failwith msg

// 8 本を仮に全部並べて実測 → PASS したものだけを curated として残す。
// FAIL したものはテストから外し、受け入れノートの gap 表に理由（要求精度と MiniNes 粒度の差）を記録する。
[<Fact>]
let ``apu_test 1-len_ctr が PASS`` () = check "1-len_ctr.nes"

[<Fact>]
let ``apu_test 2-len_table が PASS`` () = check "2-len_table.nes"

[<Fact>]
let ``apu_test 3-irq_flag が PASS`` () = check "3-irq_flag.nes"

[<Fact>]
let ``apu_test 4-jitter が PASS`` () = check "4-jitter.nes"

[<Fact>]
let ``apu_test 5-len_timing が PASS`` () = check "5-len_timing.nes"

[<Fact>]
let ``apu_test 6-irq_flag_timing が PASS`` () = check "6-irq_flag_timing.nes"

[<Fact>]
let ``apu_test 7-dmc_basics が PASS`` () = check "7-dmc_basics.nes"

[<Fact>]
let ``apu_test 8-dmc_rates が PASS`` () = check "8-dmc_rates.nes"
