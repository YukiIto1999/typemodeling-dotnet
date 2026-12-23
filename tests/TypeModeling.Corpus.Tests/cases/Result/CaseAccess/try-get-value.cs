// 持つ case のときだけ真でその値を渡す TryGetValue と初期化した Result で真の HasValue
//@ prints 42;-;数でない;True
//# shared
using TypeModeling.Domain;

//# form TryGetValue
public static class Probe
{
    public static string Run()
    {
        Result<int, string> parsed = Result.Succeeded(42);
        Result<int, string> rejected = Result.Failed("数でない");
        Succeeded<int> succeeded;
        Failed<string> failed;
        return (parsed.TryGetValue(out succeeded) ? succeeded.Value.ToString() : "-") + ";"
            + (parsed.TryGetValue(out failed) ? failed.Failure : "-") + ";"
            + (rejected.TryGetValue(out failed) ? failed.Failure : "-") + ";"
            + rejected.HasValue;
    }
}
