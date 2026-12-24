namespace TypeModeling.Tests;

/// <summary>読み取り専用として返した並びの書き換えられる collection の型への cast による書き換えの拒否の確認</summary>
internal static class ReadOnlyView
{
    /// <summary>ICollection と IList へ cast したときの要素の追加と置き換えの NotSupportedException の確認</summary>
    /// <param name="values">読み取り専用として返された並び</param>
    /// <returns>確認の完了を表す true</returns>
    /// <exception cref="InvalidOperationException">cast した型を通して書き換えられた場合</exception>
    internal static bool RejectsWrites(IReadOnlyList<int> values)
    {
        if (values is ICollection<int> collection)
            _ = Expect.Throws<NotSupportedException>(() =>
            {
                collection.Add(0);
                return collection;
            });

        if (values is IList<int> { Count: > 0 } list)
            _ = Expect.Throws<NotSupportedException>(() => list[0] = unchecked(list[0] + 1));

        return true;
    }
}
