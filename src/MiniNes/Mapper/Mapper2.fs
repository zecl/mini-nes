namespace MiniNes.Mapper

open MiniNes.Cartridge

/// Mapper 2（UxROM）: PRG 16KB バンク切替。$8000-$BFFF が可変バンク、$C000-$FFFF は最終バンク固定。
/// CHR は 8KB CHR-RAM（バンク切替なし）、ミラーはヘッダ固定、PRG-RAM なし。
/// バス衝突は非モデル化（書込値をそのまま PrgBank に・既知制限）。
/// 出典: https://www.nesdev.org/wiki/UxROM
module Mapper2 =

    /// 選択中の 16KB 可変バンク（$8000-$BFFF）。$C000-$FFFF は常に最終バンク固定。
    type State = { PrgBank: int }

    let private Bank16 = 0x4000

    let initial: State = { PrgBank = 0 }

    /// $8000-$FFFF への書き込み: 下位ビットで可変バンクを選択する。
    /// バス衝突（書込値 &= ROM[mapped]）は非モデル化（書込値をそのまま採用）。
    let write (state: State) (value: byte) : State = { state with PrgBank = int value }

    /// CPU $8000-$FFFF 読み取り。
    /// $8000-$BFFF = 可変バンク（実バンク数で modulo wrap）、$C000-$FFFF = 最終バンク固定。
    let cpuRead (state: State) (cart: Cartridge) (addr: uint16) : byte =
        let numBanks = max 1 (cart.Prg.Length / Bank16)
        let last = numBanks - 1
        let a = int addr

        let offset =
            if a < 0xC000 then
                (state.PrgBank % numBanks) * Bank16 + (a - 0x8000)
            else
                last * Bank16 + (a - 0xC000)

        cart.Prg.[offset % cart.Prg.Length]
