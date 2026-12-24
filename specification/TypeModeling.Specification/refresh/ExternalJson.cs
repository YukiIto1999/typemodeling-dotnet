using System.Text.Json;

namespace TypeModeling.Specification;

/// <summary>外部から取得した JSON の object の重複した項目を拒み知らない項目の名前を残す読み取り</summary>
/// <remarks>
/// 重複した項目の後の値を黙って選ぶと送り手と読み手で値の解釈が割れるための読む前の拒否
/// 知っている項目の外の最上位の項目の値を読まずに名前だけを返す扱い
/// 理由: 送り手の形の変化への気づき
/// </remarks>
public static class ExternalJson
{
    private static readonly JsonDocumentOptions Options = new()
    {
        AllowDuplicateProperties = false,
    };

    /// <summary>JSON の object の読み取り</summary>
    /// <param name="text">JSON の本文</param>
    /// <param name="known">読み手が知っている最上位の項目の名前</param>
    /// <returns>最上位の値と known に無い最上位の項目の名前(本文の中の順)</returns>
    /// <exception cref="JsonException">JSON でないときかどこかの object に同じ名前の項目が二つ以上あるとき</exception>
    public static (JsonElement Root, IReadOnlyList<string> UnknownMembers) Read(
        string text,
        IReadOnlyCollection<string> known
    )
    {
        using var document = JsonDocument.Parse(text, Options);
        var root = document.RootElement.Clone();
        return (
            root,
            [
                .. root.EnumerateObject()
                    .Select(member => member.Name)
                    .Where(name => !known.Contains(name)),
            ]
        );
    }
}
