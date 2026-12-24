// case の値の Result への暗黙の変換
// 相手の型を書かずに case の値を作る Result.Succeeded と Result.Failed
//@ prints True;True;False
//# shared
using TypeModeling.Domain;

//# form CaseConversion
public static class Probe
{
    public static string Run()
    {
        Result<int, string> parsed = Result.Succeeded(42);
        Result<int, string> rejected = Result.Failed("数でない");
        return (parsed == new Result<int, string>(new Succeeded<int>(42))) + ";"
            + (rejected == new Result<int, string>(new Failed<string>("数でない"))) + ";"
            + (parsed == rejected);
    }
}
