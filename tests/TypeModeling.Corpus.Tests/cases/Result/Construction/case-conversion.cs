// case の値は Result へ暗黙に変換でき、Result.Succeeded と Result.Failed は相手の型を書かずに case の値を作る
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
