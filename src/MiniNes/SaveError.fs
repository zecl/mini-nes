namespace MiniNes

// セーブ／ロードの失敗。第7部。文字列でなく DU で運ぶ（CpuError と同流儀）。
// 字を持たないので、Silk は日本語、ブラウザのデモは表示言語に合わせて出せる。
type SaveError =
    | RomNotLoaded
    | PpuNotInitialized
    | RomMismatch
    | FormatVersionMismatch of actual: int * expected: int
    | UnsupportedMapperKind of kind: int
    /// reason は直列化ライブラリの言い分。訳さずそのまま出す。
    | DeserializeFailed of reason: string
