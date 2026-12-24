using System.Diagnostics;
using System.Text.Json;

namespace TypeModeling.Testing.MsBuild;

/// <summary>MSBuild 標準出力 JSON の解析機</summary>
internal static class MsBuildJson
{
    /// <summary>MSBuild 標準出力に含まれる JSON の解析と問うた項目の検査</summary>
    /// <param name="standardOutput">-getProperty と -getItem を合わせて 2 つ以上問うた MSBuild の標準出力</param>
    /// <param name="source">記録と message に載せる送り手(評価した project)</param>
    /// <param name="propertyNames">-getProperty で問うた property 名</param>
    /// <param name="itemNames">-getItem で問うた item 名</param>
    /// <returns>問うた全ての property を持つ MSBuild 評価 JSON</returns>
    /// <exception cref="InvalidOperationException">JSON でない出力か問うた property の欠けた JSON</exception>
    /// <remarks>
    /// 行頭の <c>{</c> からの読み取り
    /// 理由: JSON より前の行に出る評価の警告
    /// JSON の入れ子の字下げ
    /// 行頭に <c>{</c> を持つ根だけ
    /// 問うていない項目は拒まずに無視
    /// 理由: 別に配布される MSBuild
    /// 無視した項目の名前だけの書き出し先:
    /// <see cref="Trace"/> の警告
    /// 利用側の受け手は <see cref="Trace.Listeners"/> の listener
    /// 書かない値
    /// 書き出しの経路: <see cref="TraceWarnings"/>
    /// listener の待機と例外による解析の結果の不変
    /// </remarks>
    internal static JsonDocument Parse(
        string standardOutput,
        string source,
        IReadOnlyCollection<string> propertyNames,
        IReadOnlyCollection<string> itemNames
    )
    {
        JsonDocument evaluation;
        try
        {
            evaluation = JsonDocument.Parse(
                standardOutput.AsMemory(
                    standardOutput.LastIndexOf("\n{", StringComparison.Ordinal) + 1
                )
            );
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                $"{source}のMSBuild評価の出力がJSONでない。\n{standardOutput}",
                exception
            );
        }

        try
        {
            var missing = MissingProperties(evaluation.RootElement, propertyNames);
            if (missing.Length > 0)
            {
                throw new InvalidOperationException(
                    $"{source}のMSBuild評価のJSONに問うたpropertyが無い: {string.Join(", ", missing)}\n{standardOutput}"
                );
            }

            var ignored = IgnoredNames(evaluation.RootElement, propertyNames, itemNames);
            if (ignored.Length > 0)
            {
                TraceWarnings.Post(
                    $"{source}のMSBuild評価のJSONの未知の項目を無視した: {string.Join(", ", ignored)}"
                );
            }

            return evaluation;
        }
        catch
        {
            evaluation.Dispose();
            throw;
        }
    }

    /// <summary>MSBuild property 値の取得</summary>
    /// <param name="evaluation">MSBuild 評価 JSON</param>
    /// <param name="propertyName">property 名</param>
    /// <returns>property 値</returns>
    internal static string Property(JsonDocument evaluation, string propertyName) =>
        evaluation.RootElement.GetProperty("Properties").GetProperty(propertyName).ToString();

    /// <summary>MSBuild item 集合の取得</summary>
    /// <param name="evaluation">MSBuild 評価 JSON</param>
    /// <param name="itemName">item 名</param>
    /// <returns>item JSON 集合</returns>
    internal static IReadOnlyList<JsonElement> Items(JsonDocument evaluation, string itemName) =>
        evaluation.RootElement.TryGetProperty("Items", out var items)
        && items.TryGetProperty(itemName, out var values)
            ? values.EnumerateArray().ToArray()
            : [];

    /// <summary>MSBuild item metadata 値の取得</summary>
    /// <param name="item">item JSON</param>
    /// <param name="name">metadata 名</param>
    /// <returns>metadata 値</returns>
    internal static string ItemValue(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) ? value.ToString() : "";

    /// <summary>問うたのに JSON に無い property 名の列挙</summary>
    /// <param name="root">MSBuild 評価 JSON の根</param>
    /// <param name="propertyNames">問うた property 名</param>
    /// <returns>欠けた property 名</returns>
    private static string[] MissingProperties(
        JsonElement root,
        IReadOnlyCollection<string> propertyNames
    )
    {
        if (propertyNames.Count == 0)
            return [];
        if (
            root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("Properties", out var properties)
            || properties.ValueKind != JsonValueKind.Object
        )
        {
            return ["Properties"];
        }

        return propertyNames.Where(name => !properties.TryGetProperty(name, out _)).ToArray();
    }

    /// <summary>問うていない項目の名前の列挙</summary>
    /// <param name="root">MSBuild 評価 JSON の根</param>
    /// <param name="propertyNames">問うた property 名</param>
    /// <param name="itemNames">問うた item 名</param>
    /// <returns>根の未知の項目と Properties と Items の問うていない名前の所在の接頭辞つきの並び</returns>
    /// <remarks>
    /// 未知の項目に数えない item の metadata
    /// 理由: MSBuild が任意の名前で付けるもの
    /// </remarks>
    private static string[] IgnoredNames(
        JsonElement root,
        IReadOnlyCollection<string> propertyNames,
        IReadOnlyCollection<string> itemNames
    ) =>
        root.EnumerateObject()
            .SelectMany(section =>
                section.Name switch
                {
                    "Properties" => UnaskedNames(section, propertyNames),
                    "Items" => UnaskedNames(section, itemNames),
                    _ => [section.Name],
                }
            )
            .ToArray();

    /// <summary>Properties か Items の中の問うていない名前の列挙</summary>
    /// <param name="section">Properties か Items の項目</param>
    /// <param name="askedNames">問うた名前</param>
    /// <returns>所在の接頭辞つきの問うていない名前</returns>
    private static IEnumerable<string> UnaskedNames(
        JsonProperty section,
        IReadOnlyCollection<string> askedNames
    ) =>
        section.Value.ValueKind == JsonValueKind.Object
            ? section
                .Value.EnumerateObject()
                .Select(entry => entry.Name)
                .Where(name => !askedNames.Contains(name, StringComparer.Ordinal))
                .Select(name => section.Name + "." + name)
            : [];
}
