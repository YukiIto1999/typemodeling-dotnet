// 基底値の型は Parse の引数の型で、generator はその型の Value を作る
//@ prints 43;negative
//# shared
using TypeModeling.Domain;

public static class Probe
{
    public static string Run() => Next(Age.Parse(42)) + ";" + Next(Age.Parse(-1));

    private static string Next(Result<Age, string> result)
    {
        if (result.IsFailed(out var failed, out var age))
            return failed.Failure;

        int next = age.Value + 1;
        return next.ToString();
    }
}
//# form Parse
[ValueObject]
public sealed partial class Age
{
    public static Result<Age, string> Parse(int value) =>
        value < 0 ? (Result<Age, string>)Result.Failed("negative") : Result.Succeeded(new Age(value));
}
