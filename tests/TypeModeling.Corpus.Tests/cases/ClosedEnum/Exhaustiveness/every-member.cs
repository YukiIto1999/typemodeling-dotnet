// 閉じた enum の全ての member を扱う switch の網羅と名前の無い値の CS8524 の TYPMOD102 による抑止
//@ prints open,closed,pending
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
    public static string Run() => Describe(Status.Open) + "," + Describe(Status.Closed) + "," + Describe(Status.Pending);
}
//# form ClosedEnumAttribute
public static partial class Probe
{
    private static string Describe(Status status)
    {
        switch (status)
        {
            case Status.Open:
                return "open";
            case Status.Closed:
                return "closed";
            case Status.Pending:
                return "pending";
            default:
                throw new InvalidOperationException();
        }
    }
}
//# form ClosedEnumAttribute from CSharp8
public static partial class Probe
{
    private static string Describe(Status status) =>
        status switch
        {
            Status.Open => "open",
            Status.Closed => "closed",
            Status.Pending => "pending",
        };
}
