// 全ての member の後の閉じた enum の型の arm には到達できず、TYPMOD006(CS8510 に対応)が報告する
//@ expect CS8510 #unreachable
//# shared
[TypeModeling.Domain.Closed]
public enum Status
{
    Open,
    Closed,
    Pending,
}
//# form ClosedEnumAttribute
public static class Statuses
{
    public static string Describe(Status status)
    {
        var text = "";
        switch (status)
        {
            case Status.Open:
                text = "open";
                break;
            case Status.Closed:
                text = "closed";
                break;
            case Status.Pending:
                text = "pending";
                break;
            case Status other: // #unreachable
                text = "other";
                break;
        }

        return text;
    }
}
//# form ClosedEnumAttribute from CSharp8
public static class Statuses
{
    public static string Describe(Status status) =>
        status switch
        {
            Status.Open => "open",
            Status.Closed => "closed",
            Status.Pending => "pending",
            Status _ => "other", // #unreachable
        };
}
