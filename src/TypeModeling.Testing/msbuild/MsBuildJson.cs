using System.Text.Json;

namespace TypeModeling.Testing.MsBuild;

/// <summary>MSBuild 標準出力 JSON の解析機</summary>
internal static class MsBuildJson
{
    /// <summary>MSBuild 標準出力に含まれる JSON の解析</summary>
    /// <param name="standardOutput">-getProperty と -getItem を合わせて 2 つ以上問うた MSBuild の標準出力</param>
    /// <returns>解析済み MSBuild 評価 JSON</returns>
    /// <remarks>
    /// 評価の警告は JSON より前の行に出るので、行頭の <c>{</c> から読む。
    /// JSON の入れ子は字下げされ、行頭に <c>{</c> を持つのは根だけである。
    /// </remarks>
    internal static JsonDocument Parse(string standardOutput) =>
        JsonDocument.Parse(standardOutput.AsMemory(
            standardOutput.LastIndexOf("\n{", StringComparison.Ordinal) + 1));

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
}
