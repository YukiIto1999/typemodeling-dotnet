// 失敗の型が Never の Result は IntoValue で、成功の型が Never の Result は IntoFailure で例外なしに値を取り出せる
//@ prints 42;数でない
//# shared
using TypeModeling.Domain;

//# form IntoValue
public static class Probe
{
    public static string Run()
    {
        Result<int, Never> always = Result.Succeeded(42);
        Result<Never, string> never = Result.Failed("数でない");
        return always.IntoValue() + ";" + never.IntoFailure();
    }
}
