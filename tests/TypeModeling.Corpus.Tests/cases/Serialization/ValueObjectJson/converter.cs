// 値オブジェクトの基底値の JSON での書き出しと Parse を通す読み込み
// Parse が拒む値と struct への null の JsonException
// class への null の null
//@ prints 42;[1,2];42;JsonException;JsonException;True
//# shared
using System;
using System.Text.Json;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        var age = Get(Age.Parse(42));
        var ages = new[] { Get(Age.Parse(1)), Get(Age.Parse(2)) };
        var read = JsonSerializer.Deserialize<Age>("42") is Age parsed ? parsed.Value : -1;
        return JsonSerializer.Serialize(age) + ";" + JsonSerializer.Serialize(ages) + ";" + read + ";"
            + Failure(() => JsonSerializer.Deserialize<Age>("-1")) + ";" + Failure(() => JsonSerializer.Deserialize<Code>("null")) + ";"
            + (JsonSerializer.Deserialize<Age>("null") == null);
    }

    private static string Failure(Action read)
    {
        try
        {
            read();
            return "read";
        }
        catch (JsonException exception)
        {
            return exception.GetType().Name;
        }
    }

    private static T Get<T>(Result<T, string> result)
    {
        if (result.IsFailed(out var failed, out var value))
            throw new InvalidOperationException(failed.Failure);

        return value;
    }
}
//# form GeneratedConverter
[ValueObject]
public sealed partial class Age
{
    public static Result<Age, string> Parse(int value) =>
        value < 0 ? (Result<Age, string>)Result.Failed("negative") : Result.Succeeded(new Age(value));
}

[ValueObject]
public readonly partial struct Code
{
    public static Result<Code, string> Parse(string value) => Result.Succeeded(new Code(value));
}
