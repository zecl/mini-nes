// MiniNes の CPU モジュール。第1部を通して育てていく。
module MiniNes.Cpu

open MiniNes.Bus

// 6502 CPU のレジスタ状態。★不変レコード（mutable なし）。
//   命令を実行するたびに「新しい CpuState を作って返す」＝どの時点の状態も書き換わらず残る
//   ＝決定論的でスナップショットが取れる（0-3 で F# の推しとして挙げた不変性の実演）。
//   メモリ（RAM）はここには持たず、Bus 側に可変配列で置く（0-3 の「ホットパスは可変」）。
type CpuState =
    { A: byte
      X: byte
      Y: byte
      SP: byte
      PC: uint16
      P: byte }

let initial () =
    { A = 0uy
      X = 0uy
      Y = 0uy
      SP = 0xFDuy
      PC = 0us
      P = 0x24uy }

// ── フラグ（ステータスレジスタ P のビット） ──
[<Literal>]
let private FlagC = 0x01uy // キャリー

[<Literal>]
let private FlagZ = 0x02uy // ゼロ

[<Literal>]
let private FlagI = 0x04uy // 割り込み禁止

[<Literal>]
let private FlagD = 0x08uy // デシマル

[<Literal>]
let private FlagV = 0x40uy // オーバーフロー

[<Literal>]
let private FlagN = 0x80uy // ネガティブ

// 値の Z（ゼロ）と N（bit7）を反映した【新しい CpuState】を返す共通ヘルパ。
// ★不変ゆえ「書き換える」でなく「新しい状態を作って返す」。
let private setZN (cpu: CpuState) (v: byte) : CpuState =
    let p = cpu.P &&& ~~~(FlagZ ||| FlagN) // Z と N をクリア
    let p = if v = 0uy then p ||| FlagZ else p
    let p = if v &&& 0x80uy <> 0uy then p ||| FlagN else p
    { cpu with P = p }

/// PC が指す 1 命令を実行し、【新しい CpuState と 新しい BusState の組】を返す。
/// ★$2002 読みが PPU のラッチをリセットする副作用があるので、read は（値, 新 Bus）を返す。
/// step 内では作業変数 b にバスを順に受け直しながら進める（型 BusState は不変・b を差し替えているだけ）。
let step (cpu: CpuState) (bus: BusState) : CpuState * BusState =
    let mutable b = bus
    let pc = cpu.PC

    // 読み: 新しい Bus も返るので b を受け直す。書き: 新しい Bus を b に受け直す。
    let rd (a: uint16) : byte =
        let v, b' = read b a
        b <- b'
        v

    let wr (a: uint16) (v: byte) = b <- write b a v

    let opcode = rd pc
    let imm () = rd (pc + 1us) // 即値
    let absAddr () = uint16 (rd (pc + 1us)) ||| (uint16 (rd (pc + 2us)) <<< 8) // 絶対アドレス

    // 分岐: 符号付きオフセット。条件成立なら PC=PC+2+offset、不成立なら PC+2。
    let branch (cond: bool) : CpuState =
        if cond then
            let off = int (sbyte (rd (pc + 1us)))
            { cpu with PC = uint16 (int pc + 2 + off) }
        else
            { cpu with PC = pc + 2us }

    let newCpu =
        match opcode with
        | 0x78uy -> { cpu with P = cpu.P ||| FlagI; PC = pc + 1us } // SEI
        | 0xD8uy -> { cpu with P = cpu.P &&& ~~~FlagD; PC = pc + 1us } // CLD
        | 0xA9uy -> // LDA #
            let v = imm ()
            setZN { cpu with A = v; PC = pc + 2us } v
        | 0xADuy -> // LDA abs
            let v = rd (absAddr ())
            setZN { cpu with A = v; PC = pc + 3us } v
        | 0xBDuy -> // LDA abs,X（palette_loop / text_loop が使う）
            let v = rd (absAddr () + uint16 cpu.X)
            setZN { cpu with A = v; PC = pc + 3us } v
        | 0x8Duy -> // STA abs
            wr (absAddr ()) cpu.A
            { cpu with PC = pc + 3us }
        | 0xA2uy -> // LDX #
            let v = imm ()
            setZN { cpu with X = v; PC = pc + 2us } v
        | 0x8Euy -> // STX abs
            wr (absAddr ()) cpu.X
            { cpu with PC = pc + 3us }
        | 0x9Auy -> { cpu with SP = cpu.X; PC = pc + 1us } // TXS（フラグ不変）
        | 0xE8uy -> // INX
            let x = cpu.X + 1uy
            setZN { cpu with X = x; PC = pc + 1us } x
        | 0x2Cuy -> // BIT abs: N=M7, V=M6, Z=(A&M)=0
            let m = rd (absAddr ())
            let p = cpu.P &&& ~~~(FlagN ||| FlagV ||| FlagZ)
            let p = if m &&& 0x80uy <> 0uy then p ||| FlagN else p
            let p = if m &&& 0x40uy <> 0uy then p ||| FlagV else p
            let p = if (cpu.A &&& m) = 0uy then p ||| FlagZ else p
            { cpu with P = p; PC = pc + 3us }
        | 0x10uy -> branch (cpu.P &&& FlagN = 0uy) // BPL（N=0）
        | 0xD0uy -> branch (cpu.P &&& FlagZ = 0uy) // BNE（Z=0）
        | 0xF0uy -> branch (cpu.P &&& FlagZ <> 0uy) // BEQ（Z=1）
        | 0xE0uy -> // CPX #: X と即値を比較
            let m = imm ()
            let p = cpu.P &&& ~~~(FlagN ||| FlagZ ||| FlagC)
            let p = if cpu.X >= m then p ||| FlagC else p
            let p = if cpu.X = m then p ||| FlagZ else p
            let p = if (cpu.X - m) &&& 0x80uy <> 0uy then p ||| FlagN else p
            { cpu with P = p; PC = pc + 2us }
        | 0x4Cuy -> { cpu with PC = absAddr () } // JMP abs
        | _ -> failwithf "未実装のオペコード: $%02X (PC=$%04X)" opcode pc

    newCpu, b
