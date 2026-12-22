// 値を持つ case の節を欠く、default 節が throw だけの switch 文は TYPMOD025 が報告する
//@ expect CS8509 #switch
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
    private static int Describe(Result<int, string> result)
    {
        switch (result.Value) // #switch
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
    private static int Describe(Result<int, string> result)
    {
        switch (result) // #switch
        {
            case Succeeded<int> s:
                return s.Value;
            default:
                throw new InvalidOperationException();
        }
    }
}
