// 失敗の型が値を持たない Result<Unit, E> の捨てても報告の無い形(失敗を見落とさない値)
// 成功の値を持つ Result<T, Never> と失敗し得る Result<Unit, E> の報告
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
