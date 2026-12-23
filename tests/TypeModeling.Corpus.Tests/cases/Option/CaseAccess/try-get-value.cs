// 持つ case のときだけ真の TryGetValue
// Some のときだけ値を渡す IsNone
// 常に真の HasValue
//@ prints 42;-;none;42;True
//# shared
using TypeModeling.Domain;

//# form TryGetValue
public static class Probe
{
    public static string Run()
    {
        Option<int> found = Option.Some(42);
        Option<int> missing = Option.None;
        Some<int> some;
        None none;
        int value;
        return (found.TryGetValue(out some) ? some.Value.ToString() : "-") + ";"
            + (found.TryGetValue(out none) ? "none" : "-") + ";"
            + (missing.TryGetValue(out none) ? "none" : "-") + ";"
            + (found.IsNone(out value) ? "-" : value.ToString()) + ";"
            + default(Option<int>).HasValue;
    }
}
