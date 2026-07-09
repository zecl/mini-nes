// CPU から見えるメモリ空間（バス）。第1部を通して育てていく。
// ★RAM は可変配列（byte[]）で in-place 更新する＝ホットパスは可変で速度を確保。
//   一方 CPU のレジスタ（CpuState）・PPU（PpuState）は不変レコード。
//   「小さな状態＝不変・大きなメモリ＝可変配列」（0-3 の使い分け）。
module MiniNes.Bus

open MiniNes.Cartridge
open MiniNes.Mapper
open MiniNes.Input
open MiniNes.Apu

// メモリ側の状態。型名は BusState（モジュール名 Bus と衝突しないように・模範解答と同じ流儀）。
// PpuState が [<NoComparison; NoEquality>] のため、それを含む BusState も同様に明示する。
[<NoComparison; NoEquality>]
type BusState =
    { Ram: byte[] // $0000-$07FF（2KB・可変配列）
      PrgRam: byte[] // $6000-$7FFF（8KB・blargg 結果領域・NROM の SRAM 相当）
      Cart: Cartridge option // $8000-$FFFF の PRG
      Mapper: MapperState // $8000-$FFFF のバンク制御（不変・第4部で追加）
      Controller: ControllerState // $4016 の 1P コントローラ（不変・第5部で追加）
      Ppu: Ppu.PpuState option // $2000-$3FFF の PPU レジスタ
      Apu: ApuState } // $4000-$4017 の APU レジスタ（第6部で追加）

let initial () =
    { Ram = Array.zeroCreate 0x800
      PrgRam = Array.zeroCreate 0x2000
      Cart = None
      Mapper = Nrom
      Controller = Controller.initial
      Ppu = None
      Apu = Apu.initial () }

/// メモリ読み。★（値, 新しい BusState）を返す。
/// $2002（PPUSTATUS）読みは PPU のアドレスラッチをリセットする【副作用】があるため、
/// 値だけでなく変化後の Bus も返す＝副作用を型で見える化する（不変設計の正直さ・0-3 の実演）。
let read (bus: BusState) (addr: uint16) : byte * BusState =
    if addr < 0x2000us then
        bus.Ram.[int (addr &&& 0x07FFus)], bus
    elif addr < 0x4000us then
        // $2002（PPUSTATUS）・$2004（OAMDATA）・$2007（PPUDATA）を扱う（8 バイト周期でミラー）。
        match bus.Ppu, bus.Cart with
        | Some p, cartOpt ->
            match addr &&& 0x0007us with
            | 0x0002us ->
                let v, p' = Ppu.PpuRegisters.readStatus p
                v, { bus with Ppu = Some p' }
            | 0x0004us -> Ppu.PpuRegisters.readOamData p, bus
            | 0x0007us ->
                match cartOpt with
                | Some cart ->
                    let v, p' = Ppu.PpuRegisters.readData p cart
                    v, { bus with Ppu = Some p' }
                | None -> 0uy, bus
            | _ -> 0uy, bus
        | None, _ -> 0uy, bus
    // $4015 読み: APU ステータス。フレーム IRQ クリアの副作用を (値, 新Bus) で見える化する（$2002/$4016 と同型・3 回目）。
    elif addr = 0x4015us then
        let apu', v = Apu.readStatus bus.Apu
        v, { bus with Apu = apu' }
    // $4016: 1P コントローラのシリアル読み。ShiftIndex が進む＝副作用を (値, 新Bus) で見える化する（$2002 と同型）。
    elif addr = 0x4016us then
        let c', bit = Controller.read bus.Controller
        bit, { bus with Controller = c' }
    // $4017 読み: 2P コントローラは未接続＝0 固定（honest gap・第5部の範囲外）。
    elif addr = 0x4017us then
        0uy, bus
    elif addr >= 0x6000us && addr < 0x8000us then
        bus.PrgRam.[int (addr - 0x6000us)], bus
    elif addr >= 0x8000us then
        match bus.Cart with
        | Some cart -> Mapper.cpuRead bus.Mapper cart addr, bus
        | None -> 0uy, bus
    else
        0uy, bus

/// メモリ書き。★新しい BusState を返す。RAM は可変配列を in-place 更新するだけなので Bus は
/// そのまま、PPU レジスタ書き込みは新しい PpuState に差し替えた Bus を返す。
let write (bus: BusState) (addr: uint16) (value: byte) : BusState =
    if addr < 0x2000us then
        bus.Ram.[int (addr &&& 0x07FFus)] <- value
        bus
    elif addr < 0x4000us then
        match bus.Ppu, bus.Cart with
        | Some p, Some cart -> { bus with Ppu = Some(Ppu.PpuRegisters.writeReg p cart (0x2000us ||| (addr &&& 0x0007us)) value) }
        | _ -> bus
    // $4014: OAM DMA。$XX00-$XXFF の 256B を OAM へコピー。
    elif addr = 0x4014us then
        match bus.Ppu with
        | Some p ->
            let page = uint16 value <<< 8
            for i in 0..255 do
                let b, _ = read bus (page + uint16 i) // RAM/PRG から読む（read は値,bus）
                p.Oam.[(int p.OamAddr + i) &&& 0xFF] <- b
            bus
        | None -> bus
    // $4016 書き: bit0 = ストローブ。High 中は読み出し位置を 0 に固定する。
    elif addr = 0x4016us then
        { bus with Controller = Controller.writeStrobe bus.Controller value }
    // $4000-$4013/$4015/$4017 書き: APU レジスタ（$4014=OAM DMA・$4016=コントローラは上の分岐が先に取る）。
    elif addr >= 0x4000us && addr <= 0x4017us then
        { bus with Apu = Apu.writeRegister bus.Apu addr value }
    elif addr >= 0x6000us && addr < 0x8000us then
        bus.PrgRam.[int (addr - 0x6000us)] <- value
        bus
    elif addr >= 0x8000us then
        { bus with Mapper = Mapper.cpuWrite bus.Mapper addr value }
    else
        bus
