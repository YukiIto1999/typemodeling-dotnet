using System.Collections.Concurrent;
using System.Diagnostics;

namespace TypeModeling.Testing.MsBuild;

/// <summary>呼び出し元から切り離した <see cref="Trace"/> の警告の書き出し</summary>
/// <remarks>
/// 呼び出し元が待たない有界の待ち行列と一つの書き手の thread
/// 書き手の寿命は process の寿命
/// 理由: 利用側の process の終了を止めない背景の thread
/// 待ち行列の満杯での警告の破棄
/// listener の例外での警告の破棄
/// 破棄した数の次に書く警告の前の別の警告での報告
/// listener の待機と例外の呼び出し元への不到達
/// </remarks>
internal static class TraceWarnings
{
    /// <summary>書き出しを待つ警告の数の上限</summary>
    private const int Capacity = 64;

    /// <summary>書き出しを待つ警告</summary>
    private static readonly BlockingCollection<string> Pending = new(Capacity);

    /// <summary>前の報告の後に破棄した警告の数</summary>
    private static long _dropped;

    /// <summary>書き手の thread の開始</summary>
    static TraceWarnings() =>
        new Thread(WriteAll)
        {
            IsBackground = true,
            Name = "TypeModeling.Testing trace warnings",
        }.Start();

    /// <summary>警告の書き出しの依頼</summary>
    /// <param name="message">警告の本文</param>
    /// <remarks>待ち行列が満杯のときの待たない破棄</remarks>
    internal static void Post(string message)
    {
        if (!Pending.TryAdd(message))
            Interlocked.Increment(ref _dropped);
    }

    /// <summary>書き手の thread の本体</summary>
    private static void WriteAll()
    {
        foreach (var message in Pending.GetConsumingEnumerable())
        {
            var dropped = Interlocked.Exchange(ref _dropped, 0);
            try
            {
                if (dropped > 0)
                    Trace.TraceWarning(
                        $"TypeModeling.Testing の書き出せなかった警告: {dropped} 件"
                    );
                Trace.TraceWarning(message);
            }
            catch (Exception)
            {
                // 利用側の listener の任意の例外
                // 書けなかった警告の破棄の数への加算
                Interlocked.Increment(ref _dropped);
            }
        }
    }
}
