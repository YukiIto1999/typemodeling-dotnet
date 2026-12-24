namespace TypeModeling.Specification;

/// <summary>応答のヘッダーが告げる取得先の廃止の予定</summary>
/// <remarks>
/// 拾うもの: Deprecation(RFC 9745)と Sunset(RFC 8594)のヘッダーと rel が deprecation か sunset の Link
/// 告知のある取得先が近いうちに形を変えるか応答しなくなるための呼び出し側での利用者への通知
/// </remarks>
public static class RetirementNotice
{
    private static readonly string[] NoticeRelations = ["deprecation", "sunset"];

    /// <summary>応答のヘッダーからの廃止の告知の一行へのまとめ</summary>
    /// <param name="headers">応答のヘッダー
    /// 名前の大文字小文字を区別しない扱い</param>
    /// <returns>告知のヘッダーを「名前: 値」で「; 」につないだ行
    /// 告知が無いときの null</returns>
    public static string? Describe(IEnumerable<KeyValuePair<string, IEnumerable<string>>> headers)
    {
        var fields = headers
            .SelectMany(header => header.Value.Select(value => (header.Key, Value: value)))
            .Where(field => IsNotice(field.Key, field.Value))
            .Select(field => $"{field.Key}: {field.Value}")
            .ToArray();
        return fields.Length > 0 ? string.Join("; ", fields) : null;
    }

    private static bool IsNotice(string name, string value) =>
        name.Equals("Deprecation", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Sunset", StringComparison.OrdinalIgnoreCase)
        || (
            name.Equals("Link", StringComparison.OrdinalIgnoreCase)
            && Relations(value)
                .Any(relation =>
                    NoticeRelations.Contains(relation, StringComparer.OrdinalIgnoreCase)
                )
        );

    /// <summary>Link の値の rel の関係の型
    /// rel の値の引用符の除去と空白での区切り(RFC 8288 §3.3)</summary>
    private static IEnumerable<string> Relations(string link) =>
        link.Split(';')
            .Skip(1)
            .Select(parameter => parameter.Split('=', 2))
            .Where(pair =>
                pair.Length == 2 && pair[0].Trim().Equals("rel", StringComparison.OrdinalIgnoreCase)
            )
            .SelectMany(pair =>
                pair[1].Trim().Trim('"').Split(' ', StringSplitOptions.RemoveEmptyEntries)
            );
}
