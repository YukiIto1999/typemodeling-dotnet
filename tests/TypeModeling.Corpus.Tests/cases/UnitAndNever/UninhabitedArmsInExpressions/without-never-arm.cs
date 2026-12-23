// Failed<Never> の arm を挙げない Result の照合の網羅と CS8509 の TYPMOD101 による抑止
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
        };
}
//# form UnionSwitchWithoutNeverArm
public static partial class Probe
{
    private static int Describe(Result<int, Never> result) =>
        result switch
        {
            Succeeded<int> s => s.Value,
        };
}
