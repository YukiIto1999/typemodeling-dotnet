using System.Text.Json;
using System.Text.Json.Serialization;
using CsCheck;
using TUnit.Core;
using TypeModeling.Domain;
using TypeModeling.Specification;

namespace TypeModeling.Tests;

/// <summary>空でない並びの JSON の配列での往復と空の配列と要素の中の重複した項目名の拒否の検証</summary>
[Verifies(typeof(SerializationCapabilities), nameof(SerializationCapabilities.NonEmptyListJson))]
public sealed class NonEmptyListJsonLaws
{
    private static readonly JsonSerializerOptions Options = FrozenJsonOptions.Frozen(
        new JsonSerializerOptions()
    );

    private static readonly JsonSerializerOptions CamelCase = FrozenJsonOptions.Frozen(
        new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }
    );

    /// <summary>要素を順に並べた JSON の配列での並びの書き込みと読み戻した等しい並び</summary>
    [Test]
    public void A_list_round_trips_through_a_JSON_array()
    {
        Gen.Int.Select(Gen.Int.Array[0, 5])
            .Sample(
                (head, tail) =>
                {
                    var list = NonEmptyList.Create(head, tail);
                    var json = JsonSerializer.Serialize(list, Options);
                    return json == "[" + string.Join(",", [head, .. tail]) + "]"
                        && list.Equals(
                            JsonSerializer.Deserialize<NonEmptyList<int>>(json, Options)
                        );
                }
            );
    }

    /// <summary>与えた設定での要素の読み書きと入れ子の並びの往復</summary>
    [Test]
    public void Items_follow_the_options_and_nested_lists_round_trip()
    {
        var items = NonEmptyList.Create(new Item(1), new Item(2));
        var nested = NonEmptyList.Create(NonEmptyList.Create(1), NonEmptyList.Create(2, 3));
        var itemsJson = JsonSerializer.Serialize(items, CamelCase);
        var nestedJson = JsonSerializer.Serialize(nested, Options);
        if (
            itemsJson != """[{"count":1},{"count":2}]"""
            || !items.Equals(JsonSerializer.Deserialize<NonEmptyList<Item>>(itemsJson, CamelCase))
        )
            throw new InvalidOperationException("要素が設定に従って往復しなかった: " + itemsJson);

        if (
            nestedJson != "[[1],[2,3]]"
            || !nested.Equals(
                JsonSerializer.Deserialize<NonEmptyList<NonEmptyList<int>>>(nestedJson, Options)
            )
        )
            throw new InvalidOperationException("入れ子の並びが往復しなかった: " + nestedJson);
    }

    /// <summary>既定の設定での要素の中の入れ子までの同じ object の重複した項目名の JsonException</summary>
    /// <remarks>エスケープを戻すと同じになる名前も重複</remarks>
    /// <param name="json">どこかの object に重複した項目名を持つ配列</param>
    [Test]
    [Arguments("""[{"n":1},{"n":1,"\u006e":2}]""")]
    [Arguments("""[{"a":{"b":1,"b":2}}]""")]
    [Arguments("""[[{"a":[{"b":{"c":1,"c":1}}]}]]""")]
    public void Duplicate_property_names_at_any_depth_inside_items_throw_JsonException(
        string json
    ) =>
        _ = Expect.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<NonEmptyList<JsonElement>>(json, Options)!
        );

    /// <summary>既定の設定での要素の型の property への重複した項目名の JsonException</summary>
    [Test]
    public void Duplicate_properties_of_an_item_type_throw_JsonException()
    {
        _ = Expect.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<NonEmptyList<Item>>("""[{"Count":1,"Count":2}]""", Options)!
        );
        _ = Expect.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<NonEmptyList<Dictionary<string, int>>>(
                """[{"n":1},{"n":1,"\u006e":2}]""",
                Options
            )!
        );
    }

    /// <summary>別の object の同じ項目名の読み取りと同じ JSON への書き戻し</summary>
    [Test]
    public void The_same_name_in_different_objects_is_not_a_duplicate()
    {
        const string json = """[{"a":{"a":1},"b":[{"a":1},{"a":2}]},{"a":3}]""";
        var list = JsonSerializer.Deserialize<NonEmptyList<JsonElement>>(json, Options)!;
        if (JsonSerializer.Serialize(list, Options) != json)
            throw new InvalidOperationException(
                "別の object の同じ項目名を読めなかった: " + JsonSerializer.Serialize(list, Options)
            );
    }

    /// <summary>空の配列と配列でない値の JsonException</summary>
    [Test]
    public void Reading_an_empty_array_or_a_non_array_throws_JsonException()
    {
        string[] invalid = ["[]", "1", """{"head":1}""", "\"1\""];
        foreach (var json in invalid)
            _ = Expect.Throws<JsonException>(() =>
                JsonSerializer.Deserialize<NonEmptyList<int>>(json, Options)!
            );

        _ = Expect.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<NonEmptyList<NonEmptyList<int>>>("[[1],[]]", Options)!
        );
    }

    /// <summary>source generator の文脈での同じ配列での往復と空の配列の拒否</summary>
    [Test]
    public void The_source_generated_context_reads_and_writes_the_same_array()
    {
        var list = NonEmptyList.Create(1, 2, 3);
        var json = JsonSerializer.Serialize(
            list,
            NonEmptyListJsonContext.Default.NonEmptyListInt32
        );
        if (
            json != "[1,2,3]"
            || !list.Equals(
                JsonSerializer.Deserialize(json, NonEmptyListJsonContext.Default.NonEmptyListInt32)
            )
        )
            throw new InvalidOperationException("source generator の文脈で往復しなかった: " + json);

        _ = Expect.Throws<JsonException>(() =>
            JsonSerializer.Deserialize("[]", NonEmptyListJsonContext.Default.NonEmptyListInt32)!
        );
    }

    /// <summary>source generator の文脈に登録した値型の要素の converter の使用</summary>
    /// <remarks>native AOT で実行時の converter の構築を通らないための条件</remarks>
    [Test]
    public void The_source_generated_context_uses_the_registered_converter()
    {
        var info = NonEmptyListRegisteredJsonContext.Default.NonEmptyListInt64;
        if (info.Converter != NonEmptyListRegisteredJsonContext.Default.Options.Converters.Single())
            throw new InvalidOperationException("登録した converter が使われなかった。");

        var json = JsonSerializer.Serialize(NonEmptyList.Create(1L, 2L), info);
        if (json != "[1,2]" || JsonSerializer.Deserialize(json, info)?.Last != 2)
            throw new InvalidOperationException("登録した converter で往復しなかった: " + json);
    }

    /// <summary>設定の命名の方針が効くことを見る要素</summary>
    /// <param name="Count">数</param>
    internal sealed record Item(int Count);
}

/// <summary>空でない並びの source generator の文脈
/// 要素の型の情報も要る文脈</summary>
[JsonSerializable(typeof(NonEmptyList<int>))]
[JsonSerializable(typeof(int))]
internal sealed partial class NonEmptyListJsonContext : JsonSerializerContext;

/// <summary>値型の要素の converter を登録した source generator の文脈</summary>
[JsonSourceGenerationOptions(Converters = [typeof(NonEmptyListJsonConverter<long>)])]
[JsonSerializable(typeof(NonEmptyList<long>))]
[JsonSerializable(typeof(long))]
internal sealed partial class NonEmptyListRegisteredJsonContext : JsonSerializerContext;
