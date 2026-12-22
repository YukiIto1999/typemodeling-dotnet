using System.Text.Json;
using CsCheck;
using TypeModeling.Domain;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;
using TypeModeling.Tests.Support;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>値オブジェクトが基底値の JSON で往復し、読むときに Parse を通ることの検証</summary>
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

    /// <summary>値オブジェクトを持つ JSON の object</summary>
    /// <param name="Label">ラベル</param>
    /// <param name="Distance">距離</param>
    internal sealed record Holder(SampleLabel Label, SampleDistance Distance);
}
