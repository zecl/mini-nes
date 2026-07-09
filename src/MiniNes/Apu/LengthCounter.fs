namespace MiniNes.Apu

/// 長さカウンタの共通ルックアップテーブル（32 エントリ）。
/// Pulse / Triangle / Noise の長さカウンタロード（$4003 / $4007 / $400B / $400F の
/// 上位 5bit）でインデックスとして使う。本格的な使用は第6部 ch6-1 以降。
/// 出典: https://www.nesdev.org/wiki/APU_Length_Counter
module LengthCounter =

    /// 5bit インデックス（0-31）→ 長さカウンタ初期値。NESdev の表と一致。
    let table =
        [| 10uy
           254uy
           20uy
           2uy
           40uy
           4uy
           80uy
           6uy
           160uy
           8uy
           60uy
           10uy
           14uy
           12uy
           26uy
           14uy
           12uy
           16uy
           24uy
           18uy
           48uy
           20uy
           96uy
           22uy
           192uy
           24uy
           72uy
           26uy
           16uy
           28uy
           32uy
           30uy |]

    /// 5bit インデックス（上位ビットは無視）から初期長さを引く。
    let lookup (index: int) : byte = table.[index &&& 0x1F]
