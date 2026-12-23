// 失敗の型が値を持たない Result<Unit, E> は捨てても失敗を見落とさないので報告しない。成功の値を持つ Result<T, Never> と、失敗し得る Result<Unit, E> は報告する
//@ expect TYPMOD017 #value
//@ expect TYPMOD017 #fallible
//# shared
using TypeModeling.Domain;

public static class Steps
{
    public static Result<Unit, Never> Apply() => Result.Succeeded(Unit.Value);

    public static Result<int, Never> Count() => Result.Succeeded(1);

    public static Result<Unit, string> Validate() => Result.Succeeded(Unit.Value);
}
//# form DiscardedValue
public static class Use
{
    public static void Discard()
    {
        Steps.Apply();
        Steps.Count(); // #value
        Steps.Validate(); // #fallible
    }
}
