module MiniNes.Tests.NestestTests

open System
open System.IO
open Xunit
open FsUnit.Xunit
open MiniNes
open MiniNes.Cartridge
open MiniNes.Cpu

// 第2部の最終機械検証ゲート。nestest.nes を $C000 から自動実行し、各命令の実行【前】の
// レジスタ状態（PC/A/X/Y/P/SP/CYC）を nestest.log（golden trace）と 1 行ずつ突合する。
// 非公式命令が始まる直前（log 5004 行目=1-indexed）までを公式範囲としてゲートする。

let private romsDir = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "roms")

// log 1 行から PC/A/X/Y/P/SP/CYC を抜く。行例:
// "C000  4C F5 C5  JMP $C5F5   A:00 X:00 Y:00 P:24 SP:FD PPU:  0, 21 CYC:7"
let private hexAfter (marker: string) (line: string) : byte =
    let i = line.IndexOf(marker) + marker.Length
    Convert.ToByte(line.Substring(i, 2), 16)

let private parseLine (line: string) =
    let pc = Convert.ToUInt16(line.Substring(0, 4), 16)
    let a = hexAfter "A:" line
    let x = hexAfter "X:" line
    let y = hexAfter "Y:" line
    let p = hexAfter "P:" line
    let sp = hexAfter "SP:" line
    let cyc = Convert.ToUInt64(line.Substring(line.IndexOf("CYC:") + 4).Trim())
    (pc, a, x, y, p, sp, cyc)

[<Fact>]
let ``nestest 公式範囲でトレースが golden ログとバイト一致する`` () =
    let romPath = Path.Combine(romsDir, "nestest.nes")
    let logPath = Path.Combine(romsDir, "nestest.log")

    if not (File.Exists romPath) then
        () // fixture 未配置ならスキップ（既存テストと同じ流儀）
    else
        let cart = parseINes (File.ReadAllBytes romPath)
        let expected = File.ReadAllLines logPath

        // nestest 自動モードは $C000 開始（SP=FD, P=24, CYC=7 は CpuState.initial と一致）。
        let mutable ctx =
            { Cpu = { CpuState.initial with PC = 0xC000us }
              Bus = { Bus.initial () with Cart = Some cart } }

        // 非公式命令が始まる直前まで（log 5004 行目=1-indexed が最初の *NOP）。
        let officialLineCount = 5003

        for i in 0 .. officialLineCount - 1 do
            let (pc, a, x, y, p, sp, cyc) = parseLine expected.[i]
            let where = sprintf "line %d (log行 %d)" i (i + 1)
            ctx.Cpu.PC |> should equal pc
            ctx.Cpu.A |> should equal a
            ctx.Cpu.X |> should equal x
            ctx.Cpu.Y |> should equal y
            ctx.Cpu.P |> should equal p
            ctx.Cpu.SP |> should equal sp
            ctx.Cpu.Cycles |> should equal cyc

            match Cpu.step ctx with
            | Ok ctx' -> ctx <- ctx'
            | Error e -> failwithf "step error at %s: %A" where e
