// Option は値を持つ Some か値を持たない None のどちらか一方を持つ
//@ prints some 42;none
//# shared
using TypeModeling.Domain;

//# form OptionType
public static class Probe
{
    public static string Run() => Describe(Option.Some(42)) + ";" + Describe(Option.None);

    private static string Describe(Option<int> found)
    {
        var value = found.Value;
        if (value is Some<int> some)
        {
            return "some " + some.Value;
        }

        if (value is None)
        {
            return "none";
        }

        return "neither";
    }
}
