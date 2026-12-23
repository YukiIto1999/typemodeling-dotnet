// Some と None の二つの arm を書いた照合は網羅である
//@ prints 42;0
//# shared
using TypeModeling.Domain;

public static partial class Probe
{
    public static string Run() => Describe(Option.Some(42)) + ";" + Describe(Option.None);
}
//# form ValueMatching
public static partial class Probe
{
    private static int Describe(Option<int> found)
    {
        switch (found.Value)
        {
            case Some<int> some:
                return some.Value;
            case None _:
                return 0;
            default:
                throw new System.InvalidOperationException();
        }
    }
}
//# form ValueMatching from CSharp8
public static partial class Probe
{
    private static int Describe(Option<int> found) =>
        found.Value switch
        {
            Some<int>(var value) => value,
            None _ => 0,
        };
}
//# form UnionMatching
public static partial class Probe
{
    private static int Describe(Option<int> found) =>
        found switch
        {
            Some<int>(var value) => value,
            None => 0,
        };
}
