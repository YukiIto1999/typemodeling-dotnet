// Option の既定値は None で、default と引数なしの構築も None を持つ
//@ prints True;True;True
//# shared
using TypeModeling.Domain;

//# form DefaultIsNone
public static class Probe
{
    public static string Run()
    {
        Option<int> fromDefault = default(Option<int>);
        Option<int> blank = new Option<int>();
        None none;
        return fromDefault.TryGetValue(out none) + ";" + (blank == Option.None) + ";" + (fromDefault.Value is None);
    }
}
