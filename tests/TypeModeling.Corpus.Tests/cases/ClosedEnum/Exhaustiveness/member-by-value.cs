// 値で数える member
// member の名前か同じ値の const か cast した定数で書いた pattern の同じ member の扱い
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
    private const Status Done = Status.Closed;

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
            case Done:
                return "closed";
            case (Status)2:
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
            Done => "closed",
            (Status)2 => "pending",
        };
}
