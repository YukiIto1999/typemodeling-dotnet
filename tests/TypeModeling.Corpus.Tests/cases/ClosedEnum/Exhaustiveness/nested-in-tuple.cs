// tuple の中の閉じた enum も、全ての member と他の要素の全ての組合せを扱えば網羅で、何も報告しない
//@ requires CSharp9
//@ prints open,urgent,later
//# shared
public static class Probe
{
    public static string Run() => Describe(Status.Open, false) + "," + Describe(Status.Closed, true) + "," + Describe(Status.Pending, false);

    private static string Describe(Status status, bool urgent) =>
        (status, urgent) switch
        {
            (Status.Open, _) => "open",
            (Status.Closed or Status.Pending, true) => "urgent",
            (Status.Closed or Status.Pending, false) => "later",
        };
}
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Status
{
    Open,
    Closed,
    Pending,
}
