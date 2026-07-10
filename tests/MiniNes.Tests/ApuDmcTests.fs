module MiniNes.Tests.ApuDmcTests

open Xunit
open FsUnit.Xunit
open MiniNes.Apu

[<Fact>]
let ``DMC: $4011 直接ロードで出力レベルが 7bit にマスクされて入る`` () =
    let s = DmcChannel.write DmcChannel.initial 1 0xFFuy // $4011（offset 1）
    DmcChannel.output s |> should equal 0x7F

[<Fact>]
let ``DMC: enable で BytesRemaining がロードされ needsByte が立つ`` () =
    let s =
        DmcChannel.initial
        |> fun s -> DmcChannel.write s 2 0x00uy // $4012 sample address
        |> fun s -> DmcChannel.write s 3 0x01uy // $4013 sample length
        |> fun s -> DmcChannel.setEnabled s true

    DmcChannel.needsByte s |> should equal true

[<Fact>]
let ``DMC: provideByte 後の再生でデルタが ±2 ずつ動き 0..127 にクランプされる`` () =
    // $4011=64 から 0xFF（全ビット 1＝+2×8）を再生 → 出力は上方向のみ・127 超えない。
    let s =
        DmcChannel.initial
        |> fun s -> DmcChannel.write s 0 0x0Fuy // 最速レート
        |> fun s -> DmcChannel.write s 1 0x40uy // 出力レベル 64
        |> fun s -> DmcChannel.write s 2 0x00uy
        |> fun s -> DmcChannel.write s 3 0x01uy
        |> fun s -> DmcChannel.setEnabled s true
        |> fun s -> DmcChannel.provideByte s 0xFFuy

    let outputs =
        (s, [ 1..3000 ])
        ||> List.scan (fun s _ -> DmcChannel.clockTimer s)
        |> List.map DmcChannel.output

    outputs |> List.forall (fun o -> o >= 64 && o <= 127) |> should equal true
    outputs |> List.exists (fun o -> o > 64) |> should equal true
