// Succeeded と Failed の二つの arm を書いた照合の網羅
//@ prints 42;数以外の入力
//# shared
using TypeModeling.Domain;

public static partial class Probe
{
    public static string Run() => Describe(Result.Succeeded(42)) + ";" + Describe(Result.Failed("数以外の入力"));
}
//# shared language
public sealed record Succeeded<T>(T Value);
public sealed record Failed<E>(E Failure);

public union Result<T, E>(Succeeded<T>, Failed<E>);

public static partial class Probe
{
    public static string Run() => Describe(new Succeeded<int>(42)) + ";" + Describe(new Failed<string>("数以外の入力"));
}
//# form ValueMatching
public static partial class Probe
{
    private static string Describe(Result<int, string> parsed)
    {
        switch (parsed.Value)
        {
            case Succeeded<int> succeeded:
                return succeeded.Value.ToString();
            case Failed<string> failed:
                return failed.Failure;
            default:
                throw new System.InvalidOperationException();
        }
    }
}
//# form ValueMatching from CSharp8
public static partial class Probe
{
    private static string Describe(Result<int, string> parsed) =>
        parsed.Value switch
        {
            Succeeded<int>(var value) => value.ToString(),
            Failed<string>(var failure) => failure,
        };
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Result<int, string> parsed) =>
        parsed switch
        {
            Succeeded<int>(var value) => value.ToString(),
            Failed<string>(var failure) => failure,
        };
}
