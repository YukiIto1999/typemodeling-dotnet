namespace TypeModeling.Corpus.Tests;

/// <summary>対の case「{case}-on-language-{何か}」と元の case の期待の一致の照合</summary>
/// <remarks>
/// 対の鍵: 同じ能力の中の「-on-language-」より前の名前の case
/// 比べるもの: case の共通の期待の診断の「{ID} #{label}」の多重集合と Probe.Run の期待の戻り値
/// ID の正規化: 言語に対応の診断がある TYPMOD の言語の ID での記述(<see cref="Expectation.Id"/>)
/// 位置の正規化: 開始行の label
/// 固有差: 対の case の「//@ differs」で理由とともに宣言した項目だけ
/// 宣言した項目が一致するときの古い宣言としての食い違い扱い
/// 理由: 一方の入力か期待だけを変えたときの検出
/// </remarks>
internal static class CorpusPairs
{
    /// <summary>対の case の名前の区切り</summary>
    public const string Marker = "-on-language-";

    /// <summary>
    /// 固有差の項目の Probe.Run の戻り値
    /// 診断の項目の「{ID} #{label}」と並ぶ項目
    /// </summary>
    public const string PrintsItem = "prints";

    /// <summary>対の case ごとの元の case との期待の一致</summary>
    /// <param name="cases">case</param>
    /// <returns>key「corpus-coverage:{能力}/{対の case}/agreement」と一致と食い違いの説明</returns>
    public static IEnumerable<(string Key, bool Covered, string Reason)> Agreements(
        IReadOnlyList<CorpusCase> cases
    )
    {
        var byName = cases.ToDictionary(@case => (@case.CapabilityId, @case.Name));
        foreach (
            var @case in cases.Where(@case =>
                @case.Name.Contains(Marker, StringComparison.Ordinal) || @case.Differences.Count > 0
            )
        )
        {
            var key = $"{CorpusCoverage.Scope}{@case.CapabilityId}/{@case.Name}/agreement";
            var marker = @case.Name.IndexOf(Marker, StringComparison.Ordinal);
            if (marker < 0)
            {
                yield return (
                    key,
                    false,
                    $"「{Marker}」の名前の対の case でないのに //@ differs を書く。固有差は対の case にだけ宣言する"
                );
            }
            else if (
                !byName.TryGetValue((@case.CapabilityId, @case.Name[..marker]), out var original)
            )
            {
                yield return (
                    key,
                    false,
                    $"対の元の case「{@case.Name[..marker]}」が同じ能力に無い"
                );
            }
            else
            {
                var reason = Disagreement(original, @case);
                yield return (key, reason is null, reason ?? "");
            }
        }
    }

    private static string? Disagreement(CorpusCase original, CorpusCase pair)
    {
        var differing = Displays(original)
            .Except(Displays(pair))
            .Concat(Displays(pair).Except(Displays(original)))
            .ToHashSet(StringComparer.Ordinal);
        if (original.Prints != pair.Prints)
        {
            differing.Add(PrintsItem);
        }

        var declared = pair
            .Differences.Select(difference => difference.Item)
            .ToHashSet(StringComparer.Ordinal);
        var undeclared = differing.Except(declared).Order(StringComparer.Ordinal).ToArray();
        var stale = declared.Except(differing).Order(StringComparer.Ordinal).ToArray();
        if (undeclared.Length + stale.Length == 0)
        {
            return null;
        }

        return $"元の case「{original.Name}」と期待が食い違う。"
            + $"宣言の無い差: [{string.Join(", ", undeclared)}]。差の無い宣言: [{string.Join(", ", stale)}]。"
            + $"元の期待: [{string.Join(", ", Displays(original))}] prints {original.Prints ?? "(なし)"}。"
            + $"対の期待: [{string.Join(", ", Displays(pair))}] prints {pair.Prints ?? "(なし)"}。"
            + "共通の期待を揃えるか、固有差を対の case に「//@ differs expect <ID> #<label> <理由>」か「//@ differs prints <理由>」で宣言する";
    }

    /// <summary>case の共通の期待の診断の表記の多重集合</summary>
    /// <param name="case">case</param>
    /// <returns>同じ表記の n 個目に「~n」を付けた表記</returns>
    private static IEnumerable<string> Displays(CorpusCase @case) =>
        @case
            .Expectations.GroupBy(expectation => expectation.Display, StringComparer.Ordinal)
            .SelectMany(group =>
                group.Select(
                    (expectation, index) => index == 0 ? group.Key : $"{group.Key}~{index + 1}"
                )
            )
            .Order(StringComparer.Ordinal);
}
