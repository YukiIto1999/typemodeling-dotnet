// union の Value の switch 文が default 節も無く case を残すときの TYPMOD033 の報告
// C# 15 の union への switch 文でも同じ報告
//@ expect TYPMOD033 #switch
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }

public sealed class Dog { }

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat()));
}
//# form ExhaustiveSwitchStatement
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        var text = "";
        switch (pet.Value) // #switch
        {
            case Cat _:
                text = "cat";
                break;
        }

        return text;
    }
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
