// struct の値オブジェクトも Parse での作成
// 032 が検出できない配列の要素の default の Value の読み出しの InvalidOperationException と Parse を経た値との不一致
//@ prints 3;InvalidOperationException;False;True
//# shared
using System;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        if (Count.Parse(3).IsFailed(out var failed, out var count))
            return failed.Failure;

        var blanks = new Count[2];
        string read;
        try
        {
            read = blanks[0].Value.ToString();
        }
        catch (InvalidOperationException exception)
        {
            read = exception.GetType().Name;
        }

        return count.Value + ";" + read + ";" + (blanks[0] == count) + ";" + (blanks[0] == blanks[1]);
    }
}
//# form ValueObjectStruct
[ValueObject]
public readonly partial struct Count
{
    public static Result<Count, string> Parse(int value) =>
        value < 0 ? (Result<Count, string>)Result.Failed("negative") : Result.Succeeded(new Count(value));
}
