// 値だけから決まる Option の型での組み合わせの method・条件式・lambda・query 式の型推論
//@ prints Some { Value = 6 };Some { Value = 10 };None;Some { Value = 7 };1
//# shared
using TypeModeling.Domain;

//# form CaseConversion
public static class Probe
{
    public static string Run()
    {
        var one = Option.Some(1);
        var picked = one == Option.None ? Option.None : one;
        return Option.Some(5).Map(x => x + 1) + ";"
            + Option.Some(5).Bind(x => x > 0 ? Option.Some(x * 2) : Option.None) + ";"
            + Option.Some(-5).Bind(x => x > 0 ? Option.Some(x * 2) : Option.None) + ";"
            + (from x in Option.Some(5) from y in Option.Some(2) select x + y) + ";"
            + picked.ValueOr(0);
    }
}
