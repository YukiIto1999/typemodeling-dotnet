using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
#if !NETSTANDARD2_0
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
#endif

namespace TypeModeling.Domain;

/// <summary>空でない並びを JSON の配列で読み書きする converter の factory</summary>
/// <remarks>
/// NonEmptyList が属性で指す型
/// 公開の理由: System.Text.Json の source generator の生成 code からの構築
/// </remarks>
public sealed class NonEmptyListJsonConverterFactory : JsonConverterFactory
{
    /// <summary>空でない並びの型かの判定</summary>
    /// <param name="typeToConvert">変換を求められた型</param>
    /// <returns>NonEmptyList の構築型なら true</returns>
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType
        && typeToConvert.GetGenericTypeDefinition() == typeof(NonEmptyList<>);

    /// <summary>要素の型に合わせた converter の構築</summary>
    /// <param name="typeToConvert">NonEmptyList の構築型</param>
    /// <param name="options">JSON serializer 設定</param>
    /// <returns>その要素の型の空でない並びの converter</returns>
    /// <exception cref="NotSupportedException">実行時に code を作れない native AOT での値型の要素</exception>
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var item = typeToConvert.GetGenericArguments()[0];
#if !NETSTANDARD2_0
        if (!RuntimeFeature.IsDynamicCodeSupported && item.IsValueType)
            throw new NotSupportedException(
                $"native AOT では要素が値型の空でない並びの converter を実行時に作れない。JsonSerializerContext に [JsonSourceGenerationOptions(Converters = [typeof(NonEmptyListJsonConverter<{item}>)])] を付ける。"
            );
#endif
        return item == typeof(object) ? new NonEmptyListJsonConverter<object>() : Closed(item);
    }

    /// <summary>実行時の要素の型で閉じた converter の構築</summary>
    /// <param name="item">要素の型
    /// native AOT では参照型だけ</param>
    /// <returns>その要素の型の converter</returns>
#if !NETSTANDARD2_0
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050:RequiresDynamicCode",
        Justification = "native AOT で届くのは参照型の要素だけで、参照型の要素の code は CreateConverter が静的に構築する object の converter と共有する。"
    )]
#endif
    private static JsonConverter Closed(Type item) =>
        (JsonConverter)
            Activator.CreateInstance(typeof(NonEmptyListJsonConverter<>).MakeGenericType(item))!;
}

/// <summary>空でない並びを JSON の配列で読み書きする converter</summary>
/// <remarks>
/// 公開の理由: native AOT の利用者による値型の要素の converter の source generator の文脈への登録
/// 要素の型の設定での要素の読み書き
/// 空の配列と配列でない値は JsonException
/// 要素の中の入れ子までの同じ object の重複した項目名も JsonException
/// </remarks>
/// <typeparam name="T">要素の型</typeparam>
public sealed class NonEmptyListJsonConverter<T> : JsonConverter<NonEmptyList<T>>
{
    /// <summary>JSON の配列からの読み込み</summary>
    /// <param name="reader">配列の先頭にある reader</param>
    /// <param name="typeToConvert">読む型</param>
    /// <param name="options">JSON serializer 設定</param>
    /// <returns>配列の要素を並べた空でない並び</returns>
    /// <exception cref="JsonException">配列でない値か空の配列か要素の中の重複した項目名</exception>
    public override NonEmptyList<T> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException("空でない並びは JSON の配列で書く。");

        JsonDuplicateProperties.Reject(reader);
        var itemInfo = ItemInfo(options);
        var items = new List<T>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            items.Add(JsonSerializer.Deserialize(ref reader, itemInfo)!);

        return items.Count == 0
            ? throw new JsonException("空の配列は空でない並びにならない。")
            : new NonEmptyList<T>([.. items]);
    }

    /// <summary>JSON の配列への書き出し</summary>
    /// <param name="writer">書き出し先</param>
    /// <param name="value">書き出す並び</param>
    /// <param name="options">JSON serializer 設定</param>
    public override void Write(
        Utf8JsonWriter writer,
        NonEmptyList<T> value,
        JsonSerializerOptions options
    )
    {
        var itemInfo = ItemInfo(options);
        writer.WriteStartArray();
        for (var index = 0; index < value.Count; index++)
            JsonSerializer.Serialize(writer, value[index], itemInfo);

        writer.WriteEndArray();
    }

    /// <summary>options が持つ要素の型の JSON の情報</summary>
    /// <param name="options">JSON serializer 設定</param>
    /// <returns>options の resolver が返した情報</returns>
    /// <remarks>型の情報を渡す JsonSerializer の overload だけの使用
    /// 理由: options を渡す overload の trim と AOT での警告(IL2026・IL3050)</remarks>
    private static JsonTypeInfo<T> ItemInfo(JsonSerializerOptions options) =>
#if NET11_0_OR_GREATER
        options.GetTypeInfo<T>();
#else
        (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));
#endif
}
