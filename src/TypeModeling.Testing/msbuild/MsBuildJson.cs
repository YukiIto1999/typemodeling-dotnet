using System.Diagnostics;
using System.Text.Json;

namespace TypeModeling.Testing.MsBuild;

/// <summary>MSBuild 標準出力 JSON の解析機</summary>
internal static class MsBuildJson
{
    /// <summary>MSBuild 標準出力に含まれる JSON の解析と、問うた項目の検査</summary>
    /// <param name="standardOutput">-getProperty と -getItem を合わせて 2 つ以上問うた MSBuild の標準出力</param>
    /// <param name="source">記録と message に載せる送り手(評価した project)</param>
    /// <param name="propertyNames">-getProperty で問うた property 名</param>
    /// <param name="itemNames">-getItem で問うた item 名</param>
    /// <returns>問うた全ての property を持つ MSBuild 評価 JSON</returns>
    /// <exception cref="InvalidOperationException">JSON でない出力か、問うた property の欠けた JSON</exception>
    /// <remarks>
    /// 評価の警告は JSON より前の行に出るので、行頭の <c>{</c> から読む。
    /// JSON の入れ子は字下げされ、行頭に <c>{</c> を持つのは根だけである。
    /// MSBuild は別に配布されるので、問うていない項目は拒まずに無視し、無視した項目の名前だけを
    /// <see cref="Trace"/> の警告として書く。利用側は <see cref="Trace.Listeners"/> の listener で受ける。値は書かない。
    /// 書き出しは <see cref="TraceWarnings"/> を通すので、listener が待っても例外を投げても解析の結果は変わらない。
    /// </remarks>
    internal static JsonDocument Parse(
        string standardOutput,
        string source,
        IReadOnlyCollection<string> propertyNames,
        IReadOnlyCollection<string> itemNames)
    {
        JsonDocument evaluation;
        try
        {
            evaluation = JsonDocument.Parse(standardOutput.AsMemory(
                standardOutput.LastIndexOf("\n{", StringComparison.Ordinal) + 1));
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                $"{source}のMSBuild評価の出力がJSONでない。\n{standardOutput}",
                exception);
        }

        try
        {
            var missing = MissingProperties(evaluation.RootElement, propertyNames);
            if (missing.Length > 0)
            {
                throw new InvalidOperationException(
                    $"{source}のMSBuild評価のJSONに問うたpropertyが無い: {string.Join(", ", missing)}\n{standardOutput}");
            }

            var ignored = IgnoredNames(evaluation.RootElement, propertyNames, itemNames);
            if (ignored.Length > 0)
            {
                TraceWarnings.Post(
                    $"{source}のMSBuild評価のJSONの未知の項目を無視した: {string.Join(", ", ignored)}");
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
        evaluation.RootElement
            .GetProperty("Properties")
            .GetProperty(propertyName)
            .ToString();

    /// <summary>MSBuild item 集合の取得</summary>
    /// <param name="evaluation">MSBuild 評価 JSON</param>
    /// <param name="itemName">item 名</param>
    /// <returns>item JSON 集合</returns>
    internal static IReadOnlyList<JsonElement> Items(
        JsonDocument evaluation,
        string itemName) =>
        evaluation.RootElement.TryGetProperty("Items", out var items) &&
        items.TryGetProperty(itemName, out var values)
            ? values.EnumerateArray().ToArray()
            : [];

    /// <summary>MSBuild item metadata 値の取得</summary>
    /// <param name="item">item JSON</param>
    /// <param name="name">metadata 名</param>
    /// <returns>metadata 値</returns>
    internal static string ItemValue(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value)
            ? value.ToString()
            : "";

    /// <summary>問うたのに JSON に無い property 名の列挙</summary>
    /// <param name="root">MSBuild 評価 JSON の根</param>
    /// <param name="propertyNames">問うた property 名</param>
    /// <returns>欠けた property 名</returns>
    private static string[] MissingProperties(JsonElement root, IReadOnlyCollection<string> propertyNames)
    {
        if (propertyNames.Count == 0)
            return [];
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("Properties", out var properties)
            || properties.ValueKind != JsonValueKind.Object)
        {
            return ["Properties"];
        }

        return propertyNames
            .Where(name => !properties.TryGetProperty(name, out _))
            .ToArray();
    }

    /// <summary>問うていない項目の名前の列挙</summary>
    /// <param name="root">MSBuild 評価 JSON の根</param>
    /// <param name="propertyNames">問うた property 名</param>
    /// <param name="itemNames">問うた item 名</param>
    /// <returns>根の未知の項目と、Properties と Items の問うていない名前を、所在の接頭辞つきで</returns>
    /// <remarks>item の metadata は MSBuild が任意の名前で付けるものなので、未知の項目に数えない</remarks>
    private static string[] IgnoredNames(
        JsonElement root,
        IReadOnlyCollection<string> propertyNames,
        IReadOnlyCollection<string> itemNames) =>
        root.EnumerateObject()
            .SelectMany(section => section.Name switch
            {
                "Properties" => UnaskedNames(section, propertyNames),
                "Items" => UnaskedNames(section, itemNames),
                _ => [section.Name],
            })
            .ToArray();

    /// <summary>Properties か Items の中の、問うていない名前の列挙</summary>
    /// <param name="section">Properties か Items の項目</param>
    /// <param name="askedNames">問うた名前</param>
    /// <returns>所在の接頭辞つきの、問うていない名前</returns>
    private static IEnumerable<string> UnaskedNames(JsonProperty section, IReadOnlyCollection<string> askedNames) =>
        section.Value.ValueKind == JsonValueKind.Object
            ? section.Value.EnumerateObject()
                .Select(entry => entry.Name)
                .Where(name => !askedNames.Contains(name, StringComparer.Ordinal))
                .Select(name => section.Name + "." + name)
            : [];
}
