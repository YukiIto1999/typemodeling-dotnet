// C# 15 の union への default 節の無い switch 文が case を残すときの TYPMOD033 の報告
//@ requires CSharp15
//@ expect TYPMOD033 #switch
//# shared
public sealed class Cat { }

public sealed class Dog { }

public union Pet(Cat, Dog);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat()));
}
//# form LanguageExhaustiveSwitchStatement
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        var text = "";
        switch (pet) // #switch
        {
            case Cat _:
                text = "cat";
                break;
        }

        return text;
    }
}
