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
        t
