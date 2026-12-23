// 複数 field の値オブジェクトの Parse の引数の field と Parse を通った組み合わせだけの値
// property と分解と全ての field による等価と record と同じ形の ToString
// struct の default の値の field の InvalidOperationException
//@ prints inverted;1-3;1-3;True;False;Interval { Low = 1, High = 3 };InvalidOperationException;True
//# shared
using System;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        if (!Interval.Parse(3, 1).IsFailed(out var rejected, out _))
            return "accepted";

        if (Interval.Parse(1, 3).IsFailed(out var failed, out var span))
            return failed.Failure;

        var (low, high) = span;
        var same = Get(Interval.Parse(1, 3));
        var other = Get(Interval.Parse(1, 4));
        var blanks = new Cell[1];
        string read;
        try
        {
            read = blanks[0].Row.ToString();
        }
        catch (InvalidOperationException exception)
        {
            read = exception.GetType().Name;
        }

        return rejected.Failure + ";" + span.Low + "-" + span.High + ";" + low + "-" + high + ";" + (span == same && span.GetHashCode() == same.GetHashCode()) + ";"
            + (span == other) + ";" + span + ";" + read + ";" + (blanks[0] != Get(Cell.Parse(0, 0)));
    }

    private static T Get<T>(Result<T, string> result)
    {
        if (result.IsFailed(out var failed, out var value))
            throw new InvalidOperationException(failed.Failure);

        return value;
    }
}
//# form MultiFieldValueObject
[ValueObject]
public sealed partial class Interval
{
    public static Result<Interval, string> Parse(int low, int high) =>
        low > high ? (Result<Interval, string>)Result.Failed("inverted") : Result.Succeeded(new Interval(low, high));
}

[ValueObject]
public readonly partial struct Cell
{
    public static Result<Cell, string> Parse(int row, int column) => Result.Succeeded(new Cell(row, column));
}
