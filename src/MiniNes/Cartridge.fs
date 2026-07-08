// カセット（iNES / NROM）。第1部では mapper 0（NROM）だけを扱う。第3部でミラーリングと
// CHR-RAM（CHR バンク数 0 の ROM）を足す。
module MiniNes.Cartridge

// ネームテーブルのミラーリング。iNES byte6 bit0: 0=水平, 1=垂直。
// （NROM は固定。動的変更するマッパーは第3部の範囲外。）
type NametableMirror =
    | Horizontal // 左右ミラー（NT0=NT1, NT2=NT3）
    | Vertical // 上下ミラー（NT0=NT2, NT1=NT3）

type Cartridge =
    { Prg: byte[]
      Chr: byte[] // CHR-RAM のときは書き込み可能な 8KB
      Mapper: int
      Mirror: NametableMirror
      ChrIsRam: bool }

// iNES（$4E $45 $53 $1A）ヘッダを検証して PRG/CHR を切り出す。NROM 前提。
let parseINes (rom: byte[]) : Cartridge =
    if
        rom.Length < 16
        || rom.[0] <> 0x4Euy
        || rom.[1] <> 0x45uy
        || rom.[2] <> 0x53uy
        || rom.[3] <> 0x1Auy
    then
        failwith "iNES ヘッダが不正です"

    let prgSize = int rom.[4] * 16384
    let chrSize = int rom.[5] * 8192
    let prg = Array.sub rom 16 prgSize
    let chrIsRam = chrSize = 0

    let chr =
        if chrIsRam then Array.zeroCreate 8192
        else Array.sub rom (16 + prgSize) chrSize

    let mapper = (int rom.[6] >>> 4) ||| (int rom.[7] &&& 0xF0)
    // iNES byte6 bit0: 0=水平ミラー, 1=垂直ミラー。
    let mirror = if rom.[6] &&& 0x01uy <> 0uy then Vertical else Horizontal
    { Prg = prg; Chr = chr; Mapper = mapper; Mirror = mirror; ChrIsRam = chrIsRam }
