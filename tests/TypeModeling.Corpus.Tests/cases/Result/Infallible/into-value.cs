// 失敗の型が Never の Result の IntoValue と成功の型が Never の Result の IntoFailure での例外なしの値の取り出し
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
