// Failed<Never> の arm を書いてもよく、到達できない arm として報告しない
//@ prints 3
//# shared
using TypeModeling.Domain;

public static partial class Probe
{
    public static string Run() => Describe(Result.Succeeded(3)).ToString();
}
//# form ValueSwitchWithoutNeverArm
public static partial class Probe
{
    private static int Describe(Result<int, Never> result) =>
        result.Value switch
        {
            Succeeded<int> s => s.Value,
            Failed<Never> f => f.Failure.Absurd<int>(),
        };
}
//# form UnionSwitchWithoutNeverArm
public static partial class Probe
{
    private static int Describe(Result<int, Never> result) =>
        result switch
        {
            Succeeded<int> s => s.Value,
            Failed<Never> f => f.Failure.Absurd<int>(),
        };
}
