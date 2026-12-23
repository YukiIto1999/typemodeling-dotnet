// default 節が throw だけの switch 文での Failed<Never> の節の不要
//@ prints 3
//# shared
using System;
using TypeModeling.Domain;

public static partial class Probe
{
    public static string Run() => Describe(Result.Succeeded(3)).ToString();
}
//# form ValueStatementWithoutNeverCase
public static partial class Probe
{
    private static int Describe(Result<int, Never> result)
    {
        switch (result.Value)
        {
            case Succeeded<int> s:
                return s.Value;
            default:
                throw new InvalidOperationException();
        }
    }
}
//# form UnionStatementWithoutNeverCase
public static partial class Probe
{
    private static int Describe(Result<int, Never> result)
    {
        switch (result)
        {
            case Succeeded<int> s:
                return s.Value;
            default:
                throw new InvalidOperationException();
        }
    }
}
