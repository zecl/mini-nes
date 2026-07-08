namespace MiniNes.Mapper

open MiniNes.Cartridge

/// Mapper の状態を表す判別共用体（「DU + モジュール関数」設計）。
/// NROM は無状態、UxROM はバンク設定を不変 State に持つ。
type MapperState =
    | Nrom
    | Uxrom of Mapper2.State

/// MapperState をディスパッチするモジュール関数群。
module Mapper =

    /// Cartridge から初期 MapperState を生成する。未対応 Mapper は None。
    let create (cart: Cartridge) : MapperState option =
        match cart.Mapper with
        | 0 -> Some Nrom
        | 2 -> Some(Uxrom Mapper2.initial)
        | _ -> None

    /// CPU $8000-$FFFF の読み取り。
    let cpuRead (state: MapperState) (cart: Cartridge) (addr: uint16) : byte =
        match state with
        | Nrom -> cart.Prg.[int (addr - 0x8000us) % cart.Prg.Length] // NROM リニア（16KB は $C000 側が $8000 側のミラー）
        | Uxrom s -> Mapper2.cpuRead s cart addr

    /// CPU $8000-$FFFF の書き込み（バンクレジスタ）。新しい MapperState を返す。
    let cpuWrite (state: MapperState) (addr: uint16) (value: byte) : MapperState =
        match state with
        | Nrom -> state // NROM はレジスタを持たず状態不変
        | Uxrom s -> Uxrom(Mapper2.write s value) // UxROM は全域でバンクレジスタ（addr 不問）
