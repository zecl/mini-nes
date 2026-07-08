namespace MiniNes.Ppu

// PPU 内部レジスタと表示状態をまとめる不変 record。第1部の最小 PpuState を、
// タイミング（Scanline/Cycle/FrameCount）・loopy（V/T/X/W）・OAM・FrameBuffer・BgLine へ拡張する。
// ★小さな状態＝不変・大きなメモリ＝可変配列。Vram/Palette/Oam/FrameBuffer/BgLine は参照共有 in-place。
[<NoComparison; NoEquality>]
type PpuState =
    { // --- CPU 側レジスタ ---
      Ctrl: byte // $2000 PPUCTRL
      Mask: byte // $2001 PPUMASK
      Status: byte // $2002 PPUSTATUS
      OamAddr: byte // $2003 OAMADDR
      Oam: byte[] // 256 バイト（スプライト属性メモリ）

      // --- loopy 内部レジスタ（スクロール・VRAM アドレス）---
      V: uint16 // 現在の VRAM アドレス (15bit)
      T: uint16 // 一時 VRAM アドレス (15bit)
      X: byte // fine X スクロール (3bit)
      W: bool // 2 回書きラッチ（false = 1 回目）

      // --- $2007 読み取り遅延バッファ ---
      ReadBuf: byte

      // --- ネームテーブル/パレット実体（第1部から継続・可変配列）---
      Vram: byte[] // ネームテーブル 2KB
      Palette: byte[] // パレット 32 バイト

      // --- スキャンライン・サイクルカウンタ ---
      Scanline: int // 0-261 (261 = pre-render)
      Cycle: int // 0-340
      FrameCount: uint64

      // --- フレームバッファ 256×240 ARGB uint32 ---
      FrameBuffer: uint32[]

      // --- スキャンライン BG 不透明マップ（sprite 0 ヒット判定用）---
      // 0 = 透明, 1〜3 = 不透明（BG カラーインデックス）
      BgLine: byte[]

      // --- NMI arm フラグ（$2000 書込で NMI-enable が 0→1 になった時に既に VBlank 中なら即発火）---
      // レベルトリガの基本仕様。Machine.stepOnce が命令後に消費して NMI エッジへ変換する。
      NmiPending: bool }

module PpuState =
    // PPUSTATUS ($2002)
    [<Literal>]
    let VBlankFlag = 0x80uy
    [<Literal>]
    let SpriteZeroHit = 0x40uy
    [<Literal>]
    let SpriteOverflow = 0x20uy
    // PPUCTRL ($2000)
    [<Literal>]
    let NmiEnable = 0x80uy // bit7: VBlank NMI 有効
    [<Literal>]
    let CtrlSpriteSize = 0x20uy // bit5: 0=8x8, 1=8x16
    [<Literal>]
    let CtrlBgPattern = 0x10uy // bit4: BG パターンテーブル選択
    [<Literal>]
    let CtrlSpritePattern = 0x08uy // bit3: スプライトパターンテーブル選択（8x8）
    [<Literal>]
    let VramIncStep = 0x04uy // bit2: 0=+1, 1=+32
    // PPUMASK ($2001)
    [<Literal>]
    let MaskSprEnable = 0x10uy // bit4: スプライト表示
    [<Literal>]
    let MaskBgEnable = 0x08uy // bit3: BG 表示
    [<Literal>]
    let MaskSprLeftClip = 0x04uy // bit2: 左端 8px スプライト
    [<Literal>]
    let MaskBgLeftClip = 0x02uy // bit1: 左端 8px BG
    // スキャンライン境界
    [<Literal>]
    let VBlankScanline = 241
    [<Literal>]
    let PreRenderScanline = 261

    // 独立配列を持つ新規 PpuState。
    let create () : PpuState =
        { Ctrl = 0uy; Mask = 0uy; Status = 0uy; OamAddr = 0uy
          Oam = Array.zeroCreate 256
          V = 0us; T = 0us; X = 0uy; W = false
          ReadBuf = 0uy
          Vram = Array.zeroCreate 0x800
          Palette = Array.zeroCreate 32
          Scanline = 0; Cycle = 0; FrameCount = 0UL
          FrameBuffer = Array.zeroCreate (256 * 240)
          BgLine = Array.zeroCreate 256
          NmiPending = false }
