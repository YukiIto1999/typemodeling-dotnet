using System.Text.Json;
using CsCheck;
using TypeModeling.Domain;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;
using TypeModeling.Tests.Support;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>値オブジェクトが基底値の JSON で往復し、読むときに Parse を通り、重複した項目名を拒むことの検証</summary>
[Verifies(typeof(SerializationCapabilities), nameof(SerializationCapabilities.ValueObjectJson))]
public sealed class ValueObjectJsonLaws
{
    private static readonly JsonSerializerOptions Options = FrozenJsonOptions.Frozen(new JsonSerializerOptions());

    /// <summary>値は基底値と同じ JSON で書かれ、読み戻すと等しい値になる。値を持つ object の property も同じ</summary>
    [Test]
    public void A_value_round_trips_through_the_JSON_of_its_underlying_value()
    {
        Gen.Select(Gen.Int[0, 1_000], Gen.Int['a', 'z'].Array[1, 8]).Sample((distanceRaw, letters) =>
        {
            var labelRaw = new string([.. letters.Select(letter => (char)letter)]);
            var holder = new Holder(Parsed.Value(SampleLabel.Parse(labelRaw)), Parsed.Value(SampleDistance.Parse(distanceRaw)));
            var json = JsonSerializer.Serialize(holder, Options);
            return json == JsonSerializer.Serialize(new { Label = labelRaw, Distance = distanceRaw }, Options) &&
                   JsonSerializer.Deserialize<Holder>(json, Options) == holder;
        });
    }

    /// <summary>Parse が拒む JSON と struct への null は JsonException になり、class への null は null になる</summary>
    [Test]
    public void Rejected_values_and_null_structs_throw_JsonException()
    {
        Gen.Int[-1_000, -1].Sample(raw =>
        {
            _ = Expect.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleDistance>(raw.ToString(System.Globalization.CultureInfo.InvariantCulture), Options));
            _ = Expect.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleLabel>("\"  \"", Options)!);
            _ = Expect.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleDistance>("null", Options));
            return JsonSerializer.Deserialize<SampleLabel>("null", Options) is null;
        });
    }

    /// <summary>複数 field の値は field を property に持つ object で書かれ、命名の方針に従い、読み戻すと等しい値になる</summary>
    [Test]
    public void A_multi_field_value_round_trips_through_an_object_of_its_fields()
    {
        var camel = FrozenJsonOptions.Frozen(new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        Gen.Select(Gen.Int[-5, 5], Gen.Int[0, 5], Gen.OneOfConst<int?>(null, 1)).Sample((low, width, rank) =>
        {
            var range = Parsed.Value(SampleRange.Parse(low, low + width));
            var entry = Parsed.Value(SampleEntry.Parse("entry", rank));
            var json = JsonSerializer.Serialize(range, camel);
            var entryJson = JsonSerializer.Serialize(entry, Options);
            return json == JsonSerializer.Serialize(new { low, high = low + width }, Options) &&
                   JsonSerializer.Deserialize<SampleRange>(json, camel) == range &&
                   entryJson == JsonSerializer.Serialize(new { Name = "entry", Rank = rank }, Options) &&
                   JsonSerializer.Deserialize<SampleEntry>(entryJson, Options) == entry;
        });
    }

    /// <summary>property の名前は PropertyNameCaseInsensitive のときだけ大文字と小文字を区別せずに照合する</summary>
    [Test]
    public void Multi_field_property_names_match_case_insensitively_only_when_asked()
    {
        var insensitive = FrozenJsonOptions.Frozen(new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        _ = Expect.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleRange>("""{"low":1,"high":2}""", Options)!);
        if (JsonSerializer.Deserialize<SampleRange>("""{"low":1,"HIGH":2}""", insensitive) != Parsed.Value(SampleRange.Parse(1, 2)))
            throw new InvalidOperationException("大文字と小文字を区別しない照合で読めなかった");
    }

    /// <summary>object でない JSON、欠けた、重複した、未知の property、受け取れない null、Parse が拒む組み合わせは JsonException になる</summary>
    [Test]
    [Arguments("[1, 2]")]
    [Arguments("""{"Low":1}""")]
    [Arguments("""{"Low":1,"High":2,"Low":0}""")]
    [Arguments("""{"Low":1,"High":2,"Width":1}""")]
    [Arguments("""{"Low":2,"High":1}""")]
    [Arguments("""{"Low":null,"High":1}""")]
    public void Malformed_multi_field_JSON_throws_JsonException(string json) =>
        _ = Expect.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleRange>(json, Options)!);

    /// <summary>既定の設定でも、基底値と field の中の入れ子の object の重複した項目名は JsonException になる</summary>
    /// <remarks>エスケープを戻すと同じになる名前も重複とする</remarks>
    [Test]
    public void Duplicate_property_names_inside_the_value_throw_JsonException()
    {
        _ = Expect.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleSpot>("""{"X":1,"Y":2,"X":3}""", Options)!);
        _ = Expect.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleSpot>("""{"X":1,"Y":2,"\u0059":3}""", Options)!);
        _ = Expect.Throws<JsonException>(() => JsonSerializer.Deserialize<SamplePin>("""{"Name":"a","At":{"X":1,"Y":2,"Y":3}}""", Options)!);
    }

    /// <summary>重複の無い入れ子の object を持つ値は往復する</summary>
    [Test]
    public void Values_with_nested_objects_round_trip()
    {
        var spot = Parsed.Value(SampleSpot.Parse(new SampleCoordinates(1, 2)));
        var pin = Parsed.Value(SamplePin.Parse("a", new SampleCoordinates(3, 4)));
        var spotJson = JsonSerializer.Serialize(spot, Options);
        var pinJson = JsonSerializer.Serialize(pin, Options);
        if (spotJson != """{"X":1,"Y":2}""" || JsonSerializer.Deserialize<SampleSpot>(spotJson, Options) != spot)
            throw new InvalidOperationException("基底値の object が往復しなかった: " + spotJson);

        if (pinJson != """{"Name":"a","At":{"X":3,"Y":4}}""" || JsonSerializer.Deserialize<SamplePin>(pinJson, Options) != pin)
            throw new InvalidOperationException("field の object が往復しなかった: " + pinJson);
    }

    /// <summary>null を受け取らない参照の field の null は JsonException になり、Nullable の field の null は値になる</summary>
    [Test]
    public void A_null_is_read_only_into_a_field_that_accepts_it()
    {
        _ = Expect.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleEntry>("""{"Name":null,"Rank":1}""", Options));
        if (JsonSerializer.Deserialize<SampleEntry>("""{"Name":"a","Rank":null}""", Options) != Parsed.Value(SampleEntry.Parse("a", null)))
            throw new InvalidOperationException("Nullable の field の null を読めなかった");
    }

    /// <summary>値オブジェクトを持つ JSON の object</summary>
    /// <param name="Label">ラベル</param>
    /// <param name="Distance">距離</param>
    internal sealed record Holder(SampleLabel Label, SampleDistance Distance);
}
