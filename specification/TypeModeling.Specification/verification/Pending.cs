namespace TypeModeling.Specification;

/// <summary>まだ満たさない検査の台帳の項目</summary>
/// <param name="Key">
/// 検査が自分を名乗る名前か * で任意の文字列に当たる型
/// 受け持ちの先頭(scope)で始まる型と最初の * より前が受け持ちの先頭の
/// 前の部分である型(corpus:Roslyn*: は Roslyn ごとの全ての host の受け持ち)のその受け持ちの検査による照らし
/// </param>
/// <param name="Stage">満たす予定の段階(S3 など)</param>
/// <param name="Reason">まだ満たさない理由</param>
public sealed record PendingItem(string Key, string Stage, string Reason);

/// <summary>一つの検査の結果</summary>
/// <param name="Evaluated">評価した key の全て</param>
/// <param name="Failures">失敗した key と失敗の説明</param>
public sealed record CheckOutcome(
    IReadOnlyCollection<string> Evaluated,
    IReadOnlyDictionary<string, string> Failures
);

/// <summary>
/// まだ満たさない検査の台帳(verification/pending/*.tsv)
/// 厳格な期待される失敗で台帳の key が失敗しなければならない台帳
/// </summary>
/// <remarks>
/// ファイルの検査の受け持ちごとの分割と全てのファイルを通した key の一意
/// 各行: 「key・段階・理由」のタブ区切り
/// # で始まる行と空行の読み飛ばし
/// 段階が進むほど減るだけの台帳
/// 受入(S6)の条件: 台帳が空であること
/// </remarks>
public static class Pending
{
    /// <summary>台帳の全ての項目</summary>
    public static IReadOnlyDictionary<string, PendingItem> Items { get; } = Load();

    /// <summary>検査の結果のこの台帳との照合と食い違いの戻り値</summary>
    /// <param name="scope">この検査が受け持つ key の先頭</param>
    /// <param name="outcome">検査の結果</param>
    /// <returns>台帳に無い失敗・台帳にあるのに通った key・台帳にあるのに評価しなかった key の説明</returns>
    public static IReadOnlyList<string> Reconcile(string scope, CheckOutcome outcome) =>
        Reconcile(scope, outcome, Items);

    /// <summary>検査の結果の台帳との照合と食い違いの戻り値</summary>
    /// <remarks>
    /// 台帳の型に当たる評価した key の全ての失敗と受け持ちが照らす型のどれか一つの評価した key への当たり
    /// 複数の受け持ちが照らす型のそれぞれの受け持ちで評価した key への当たり
    /// </remarks>
    /// <param name="scope">この検査が受け持つ key の先頭</param>
    /// <param name="outcome">検査の結果</param>
    /// <param name="items">台帳</param>
    /// <returns>台帳に無い失敗・台帳にあるのに通った key・台帳にあるのに評価しなかった型の説明</returns>
    public static IReadOnlyList<string> Reconcile(
        string scope,
        CheckOutcome outcome,
        IReadOnlyDictionary<string, PendingItem> items
    )
    {
        var unexpected = outcome
            .Failures.Where(failure => !items.Keys.Any(pattern => Matches(pattern, failure.Key)))
            .Select(failure => $"{failure.Key}: {failure.Value}");
        var mismatches = items
            .Keys.Where(pattern => Governs(scope, pattern))
            .SelectMany(pattern => Disagreements(pattern, outcome));
        return [.. unexpected.Concat(mismatches).Order(StringComparer.Ordinal)];
    }

    /// <summary>受け持ちの検査が台帳の型を照らすか</summary>
    /// <param name="scope">検査が受け持つ key の先頭</param>
    /// <param name="pattern">台帳の型</param>
    /// <returns>型が受け持ちの先頭で始まるか最初の * より前が受け持ちの先頭の前の部分のときの true</returns>
    public static bool Governs(string scope, string pattern)
    {
        var star = pattern.IndexOf('*', StringComparison.Ordinal);
        return pattern.StartsWith(scope, StringComparison.Ordinal)
            || (star >= 0 && scope.StartsWith(pattern[..star], StringComparison.Ordinal));
    }

    /// <summary>key が台帳の型に当たるか
    /// 型の * は任意の文字列(空を含む)への当たり</summary>
    /// <param name="pattern">台帳の型</param>
    /// <param name="key">検査の key</param>
    /// <returns>当たるなら true</returns>
    public static bool Matches(string pattern, string key)
    {
        var parts = pattern.Split('*');
        if (parts.Length == 1)
        {
            return string.Equals(pattern, key, StringComparison.Ordinal);
        }

        if (!key.StartsWith(parts[0], StringComparison.Ordinal))
        {
            return false;
        }

        var position = parts[0].Length;
        foreach (var part in parts[1..^1])
        {
            var found = key.IndexOf(part, position, StringComparison.Ordinal);
            if (found < 0)
            {
                return false;
            }

            position = found + part.Length;
        }

        return key.Length - position >= parts[^1].Length
            && key.EndsWith(parts[^1], StringComparison.Ordinal);
    }

    private static IEnumerable<string> Disagreements(string pattern, CheckOutcome outcome)
    {
        var matched = outcome.Evaluated.Where(key => Matches(pattern, key)).ToArray();
        return matched.Length == 0
            ? [$"{pattern}: 台帳にあるが検査に無い。台帳から消すか key を直す"]
            : matched
                .Where(key => !outcome.Failures.ContainsKey(key))
                .Select(key => $"{key}: 台帳の {pattern} にあるが通った。台帳を狭めるか消す");
    }

    private static Dictionary<string, PendingItem> Load()
    {
        var assembly = typeof(Pending).Assembly;
        var items = new Dictionary<string, PendingItem>(StringComparer.Ordinal);
        foreach (
            var name in assembly
                .GetManifestResourceNames()
                .Where(name => name.StartsWith("verification/pending/", StringComparison.Ordinal))
        )
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            foreach (
                var line in reader
                    .ReadToEnd()
                    .Split('\n')
                    .Select(line => line.TrimEnd('\r'))
                    .Where(line => line.Length > 0 && line[0] != '#')
            )
            {
                var item = Parse(name, line);
                if (!items.TryAdd(item.Key, item))
                {
                    throw new InvalidOperationException(
                        $"{name} の key {item.Key} が台帳の別の行と重なる"
                    );
                }
            }
        }

        return items;
    }

    private static PendingItem Parse(string file, string line)
    {
        var fields = line.Split('\t');
        if (fields.Length != 3 || fields.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException(
                $"{file} の行が「key、段階、理由」のタブ区切りでない: {line}"
            );
        }

        return new(fields[0], fields[1], fields[2]);
    }
}
