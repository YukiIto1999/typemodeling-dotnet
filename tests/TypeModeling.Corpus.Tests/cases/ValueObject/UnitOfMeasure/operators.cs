// [Quantity] の値オブジェクトは同じ単位の加減、数との乗除、同じ単位どうしの商を持つ。結果は Parse を通り、通らなければ ArithmeticException、桁あふれは OverflowException になる
//@ prints 8;4;18;18;3;3;ArithmeticException;OverflowException
//# shared
using System;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        var six = Get(Meters.Parse(6));
        var two = Get(Meters.Parse(2));
        int ratio = six / two;
        return (six + two).Value + ";" + (six - two).Value + ";" + (six * 3).Value + ";" + (3 * six).Value + ";" + (six / 2).Value + ";" + ratio + ";"
            + Failure(() => two - six) + ";" + Failure(() => Get(Meters.Parse(int.MaxValue)) + two);
    }

    private static string Failure(Func<Meters> operation)
    {
        try
        {
            return operation().Value.ToString();
        }
        catch (ArithmeticException exception)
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
//# form Quantity
[ValueObject, Quantity]
public readonly partial struct Meters
{
    public static Result<Meters, string> Parse(int value) =>
        value < 0 ? (Result<Meters, string>)Result.Failed("negative") : Result.Succeeded(new Meters(value));
}
