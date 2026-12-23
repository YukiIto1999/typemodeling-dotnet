// 名前付きの member を残す switch は網羅でなく、switch 式は compiler の CS8509 が、default 節が throw だけの switch 文は TYPMOD025 が報告する
//@ expect CS8509 #switch
//@ prints open,closed
//# shared
using System;

[TypeModeling.Domain.Closed]
public enum Status
{
    Open,
    Closed,
    Pending,
}

public static partial class Probe
{
    public static string Run() => Describe(Status.Open) + "," + Describe(Status.Closed);
}
//# form ClosedEnumAttribute
public static partial class Probe
{
    private static string Describe(Status status)
    {
        switch (status) // #switch
        {
            case Status.Open:
                return "open";
            case Status.Closed:
                return "closed";
            default:
                throw new InvalidOperationException();
        }
    }
}
//# form ClosedEnumAttribute from CSharp8
public static partial class Probe
{
    private static string Describe(Status status) =>
        status switch // #switch
        {
            Status.Open => "open",
            Status.Closed => "closed",
        };
}
