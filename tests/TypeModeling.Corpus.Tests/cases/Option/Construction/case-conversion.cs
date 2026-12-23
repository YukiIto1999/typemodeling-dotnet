// Some と None の値は Option へ暗黙に変換できる
//@ prints True;True;False
//# shared
using TypeModeling.Domain;

//# form CaseConversion
public static class Probe
{
    public static string Run()
    {
        Option<int> found = Option.Some(42);
        Option<int> missing = Option.None;
        return (found == new Option<int>(new Some<int>(42))) + ";"
            + (missing == new Option<int>(default(None))) + ";"
            + (found == missing);
    }
}
