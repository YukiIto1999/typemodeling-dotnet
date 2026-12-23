using System.Text.Json;

namespace TypeModeling.Domain;

/// <summary>JSON の値の中の同じ object の重複した項目名の拒否</summary>
/// <remarks>
/// 公開の理由: 生成する値オブジェクトの JSON の converter からの呼び出し
/// 設定の AllowDuplicateProperties と要素の型の converter に依らない拒否
/// 項目名の比較はエスケープを戻した名前の序数での一致
/// </remarks>
public static class JsonDuplicateProperties
{
    /// <summary>reader の位置の値の入れ子までの全ての object の重複した項目名の拒否</summary>
    /// <param name="reader">値の先頭の token にある reader の写し
    /// 呼び出し元の reader の位置は不変</param>
    /// <remarks>値全体を読み込み済みの reader が前提
    /// converter の Read が受け取る reader での前提の成立</remarks>
    /// <exception cref="JsonException">同じ object の中の重複した項目名</exception>
    public static void Reject(Utf8JsonReader reader)
    {
        if (reader.TokenType is not (JsonTokenType.StartObject or JsonTokenType.StartArray))
            return;

        var start = reader.CurrentDepth;
        List<HashSet<string>>? scopes = null;
        var open = 0;
        if (reader.TokenType == JsonTokenType.StartObject)
            Enter(ref scopes, ref open);

        while (reader.Read() && reader.CurrentDepth > start)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                    Enter(ref scopes, ref open);
                    break;
                case JsonTokenType.EndObject:
                    open--;
                    break;
                case JsonTokenType.PropertyName:
                    var name = reader.GetString()!;
                    if (!scopes![open - 1].Add(name))
                        throw new JsonException($"JSON の object に項目名 {name} が重複している。");

                    break;
            }
        }
    }

    /// <summary>開いた object の項目名の集合の用意</summary>
    /// <param name="scopes">開いている object の深さごとの項目名の集合
    /// 最初の object までは null</param>
    /// <param name="open">開いている object の数</param>
    /// <remarks>閉じた object の集合の同じ深さでの使い回し</remarks>
    private static void Enter(ref List<HashSet<string>>? scopes, ref int open)
    {
        scopes ??= [];
        if (open == scopes.Count)
            scopes.Add(new HashSet<string>(StringComparer.Ordinal));
        else
            scopes[open].Clear();

        open++;
    }
}
