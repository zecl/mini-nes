// カセット（iNES / NROM）。第1部では mapper 0（NROM）だけを扱う。
module MiniNes.Cartridge

type Cartridge =
    { Prg: byte[]
      Chr: byte[]
      Mapper: int }

// iNES（$4E $45 $53 $1A = "NES" + $1A）ヘッダを検証して PRG/CHR を切り出す。NROM 前提。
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

    let chr =
        if chrSize = 0 then Array.zeroCreate 8192
        else Array.sub rom (16 + prgSize) chrSize

    let mapper = (int rom.[6] >>> 4) ||| (int rom.[7] &&& 0xF0)
    { Prg = prg; Chr = chr; Mapper = mapper }
