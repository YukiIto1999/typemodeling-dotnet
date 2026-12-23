using System.Text.Json;

namespace TypeModeling.Specification;

/// <summary>外部から取得した JSON の object を、重複した項目を拒み、知らない項目の名前を残して読む</summary>
/// <remarks>
/// 重複した項目の後の値を黙って選ぶと、送り手と読み手で値の解釈が割れるので、読む前に拒む。
/// 知っている項目の外の最上位の項目は値を読まず、送り手の形の変化に気づけるよう名前だけを返す
/// </remarks>
public static class ExternalJson
{
    private static readonly JsonDocumentOptions Options = new() { AllowDuplicateProperties = false };

    /// <summary>JSON の object を読む</summary>
    /// <param name="text">JSON の本文</param>
    /// <param name="known">読み手が知っている最上位の項目の名前</param>
    /// <returns>最上位の値と、known に無い最上位の項目の名前(本文の中の順)</returns>
    /// <exception cref="JsonException">JSON でないか、どこかの object に同じ名前の項目が二つ以上あるとき</exception>
    public static (JsonElement Root, IReadOnlyList<string> UnknownMembers) Read(string text, IReadOnlyCollection<string> known)
    {
        using var document = JsonDocument.Parse(text, Options);
        var root = document.RootElement.Clone();
        return (root, [.. root.EnumerateObject().Select(member => member.Name).Where(name => !known.Contains(name))]);
    }
}
