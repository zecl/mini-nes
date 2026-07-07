namespace MiniNes.Cpu

// opcode 1 バイト → InstructionEntry の 256 要素テーブル。ここに「命令 × モード × 実行関数」が
// 集約される。第1部の巨大 match が、この表引き＋関数呼び出しに置き換わる。
// Task 1（ch2-1）ではまず Hello,World! が使うオペコードだけを配線する。以降のタスクで埋めていく。
module OpcodeTable =
    let private entry mnem mode cyc pagePenalty exec : InstructionEntry =
        { Mnemonic = mnem
          Mode = mode
          BaseCycles = cyc
          HasPagePenalty = pagePenalty
          Execute = exec }

    let table: InstructionEntry option[] =
        let t = Array.create 256 None
        let set (op: int) e = t.[op] <- Some e

        set 0x78 (entry "SEI" Implied 2 false Execute.sei)
        set 0xD8 (entry "CLD" Implied 2 false Execute.cld)
        set 0xA9 (entry "LDA" Immediate 2 false Execute.lda)
        set 0xAD (entry "LDA" Absolute 4 false Execute.lda)
        set 0xBD (entry "LDA" AbsoluteX 4 true Execute.lda)
        set 0x8D (entry "STA" Absolute 4 false Execute.sta)
        set 0xA2 (entry "LDX" Immediate 2 false Execute.ldx)
        set 0x8E (entry "STX" Absolute 4 false Execute.stx)
        set 0x9A (entry "TXS" Implied 2 false Execute.txs)
        set 0xE8 (entry "INX" Implied 2 false Execute.inx)
        set 0x2C (entry "BIT" Absolute 4 false Execute.bit)
        // ★分岐は条件（フラグ）を Execute.bpl/bne/beq に閉じ込め済み。固定 bool は渡さない。
        set 0x10 (entry "BPL" Relative 2 false Execute.bpl)
        set 0xD0 (entry "BNE" Relative 2 false Execute.bne)
        set 0xF0 (entry "BEQ" Relative 2 false Execute.beq)
        set 0xE0 (entry "CPX" Immediate 2 false Execute.cpx)
        set 0x4C (entry "JMP" Absolute 3 false Execute.jmp)

        // ── ch2-3: ロード/ストア/転送/フラグ操作（★indexed read=LDA/LDX/LDY の absX/absY/indY のみ
        //    ページペナルティ true。store 系は false=BaseCycles に含む）──
        set 0xA5 (entry "LDA" ZeroPage 3 false Execute.lda)
        set 0xB5 (entry "LDA" ZeroPageX 4 false Execute.lda)
        set 0xB9 (entry "LDA" AbsoluteY 4 true Execute.lda)
        set 0xA1 (entry "LDA" IndirectX 6 false Execute.lda)
        set 0xB1 (entry "LDA" IndirectY 5 true Execute.lda)
        set 0xA6 (entry "LDX" ZeroPage 3 false Execute.ldx)
        set 0xB6 (entry "LDX" ZeroPageY 4 false Execute.ldx)
        set 0xAE (entry "LDX" Absolute 4 false Execute.ldx)
        set 0xBE (entry "LDX" AbsoluteY 4 true Execute.ldx)
        set 0xA0 (entry "LDY" Immediate 2 false Execute.ldy)
        set 0xA4 (entry "LDY" ZeroPage 3 false Execute.ldy)
        set 0xB4 (entry "LDY" ZeroPageX 4 false Execute.ldy)
        set 0xAC (entry "LDY" Absolute 4 false Execute.ldy)
        set 0xBC (entry "LDY" AbsoluteX 4 true Execute.ldy)
        set 0x85 (entry "STA" ZeroPage 3 false Execute.sta)
        set 0x95 (entry "STA" ZeroPageX 4 false Execute.sta)
        set 0x9D (entry "STA" AbsoluteX 5 false Execute.sta)
        set 0x99 (entry "STA" AbsoluteY 5 false Execute.sta)
        set 0x81 (entry "STA" IndirectX 6 false Execute.sta)
        set 0x91 (entry "STA" IndirectY 6 false Execute.sta)
        set 0x86 (entry "STX" ZeroPage 3 false Execute.stx)
        set 0x96 (entry "STX" ZeroPageY 4 false Execute.stx)
        set 0x84 (entry "STY" ZeroPage 3 false Execute.sty)
        set 0x94 (entry "STY" ZeroPageX 4 false Execute.sty)
        set 0x8C (entry "STY" Absolute 4 false Execute.sty)
        set 0xAA (entry "TAX" Implied 2 false Execute.tax)
        set 0xA8 (entry "TAY" Implied 2 false Execute.tay)
        set 0x8A (entry "TXA" Implied 2 false Execute.txa)
        set 0x98 (entry "TYA" Implied 2 false Execute.tya)
        set 0xBA (entry "TSX" Implied 2 false Execute.tsx)
        set 0x18 (entry "CLC" Implied 2 false Execute.clc)
        set 0x38 (entry "SEC" Implied 2 false Execute.sec)
        set 0x58 (entry "CLI" Implied 2 false Execute.cli)
        set 0xF8 (entry "SED" Implied 2 false Execute.sed)
        set 0xB8 (entry "CLV" Implied 2 false Execute.clv)
        set 0xEA (entry "NOP" Implied 2 false Execute.nop)
        t
