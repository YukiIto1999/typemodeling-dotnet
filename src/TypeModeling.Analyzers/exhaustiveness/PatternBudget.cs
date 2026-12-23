namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>一つの switch の全ての pattern の巡回で訪れる部分 pattern の数の予算</summary>
/// <remarks>
/// 幅の広い positional と property と list の部分 pattern と多くの arm の訪問の総数の抑え
/// 理由: 入れ子の深さだけの上限での幅の無制限
/// 予算を使い切った巡回の全ての枝の打ち切りと未判定の返却
/// </remarks>
internal sealed class PatternBudget
{
    /// <summary>一つの switch で訪れる部分 pattern の数の上限</summary>
    /// <remarks>手で書く switch の部分 pattern の数を十分に超え訪問ごとに位置と覆う pattern を計算しても解析の時間に収まる値</remarks>
    internal const int Elements = 4096;

    /// <summary>残りの訪問の数</summary>
    private int _remaining = Elements;

    /// <summary>一つの部分 pattern の訪問の予算からの減算</summary>
    /// <returns>予算の内なら true で使い切っていれば false</returns>
    internal bool TrySpend()
    {
        if (_remaining == 0)
            return false;

        _remaining--;
        return true;
    }
}
