// 複数 field の値オブジェクトの field を property に持つ JSON の object での書き出しと Parse を通す読み込み
// property の欠け・重複・未知の名前と Parse が拒む組み合わせの JsonException
//@ prints {"Low":1,"High":3};{"low":1,"high":3};True;JsonException;JsonException;JsonException;JsonException
//# shared
using System;
using System.Text.Json;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        var span = Interval.Parse(1, 3).IsFailed(out var failed, out var value) ? throw new InvalidOperationException(failed.Failure) : value;
        var camel = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var json = JsonSerializer.Serialize(span, camel);
        return JsonSerializer.Serialize(span) + ";" + json + ";" + (JsonSerializer.Deserialize<Interval>(json, camel) == span) + ";"
            + Failure("{\"Low\":1}") + ";" + Failure("{\"Low\":1,\"High\":3,\"High\":4}") + ";" + Failure("{\"Low\":1,\"High\":3,\"Mid\":2}") + ";"
            + Failure("{\"Low\":3,\"High\":1}");
    }

    private static string Failure(string json)
    {
        try
        {
            JsonSerializer.Deserialize<Interval>(json);
            return "read";
        }
        catch (JsonException exception)
        {
            return exception.GetType().Name;
        }
    }
}
//# form GeneratedConverter
[ValueObject]
public sealed partial class Interval
{
    public static Result<Interval, string> Parse(int low, int high) =>
        low > high ? (Result<Interval, string>)Result.Failed("inverted") : Result.Succeeded(new Interval(low, high));
}
