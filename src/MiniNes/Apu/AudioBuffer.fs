namespace MiniNes.Apu

/// APU PCM サンプルのリングバッファ操作（int16）。
/// 不変 record（ApuState）との両立のため、バッファ配列は in-place 更新し、
/// 書き込み位置 / 未読数だけを戻り値で返す（Ram / Controllers と同型）。
/// ApuState には依存しない（配列 + index のみ操作）。
module AudioBuffer =

    /// バッファ長（約 186ms @44.1kHz。アンダーラン余裕を持たせる）。
    [<Literal>]
    let Capacity = 8192

    /// 1 サンプルを push する。満杯時は最古を上書き（テスト安定優先）。
    /// 戻り値は更新後の (write, count)。
    let push (buffer: int16[]) (write: int) (count: int) (sample: int16) : int * int =
        buffer.[write] <- sample
        let write' = (write + 1) % Capacity
        // 満杯なら count 据え置き（最古上書き＝実効 read ポインタが自動で前進）、未満なら +1
        let count' = if count >= Capacity then Capacity else count + 1
        (write', count')

    /// 未読サンプル（count 個）を時系列順で配列コピーして返す。
    /// 最古は (write - count) 位置。呼び出し側で count を 0 に戻すこと。
    let drain (buffer: int16[]) (write: int) (count: int) : int16[] =
        let result = Array.zeroCreate<int16> count
        let start = (write - count + Capacity) % Capacity

        for i in 0 .. count - 1 do
            result.[i] <- buffer.[(start + i) % Capacity]

        result
