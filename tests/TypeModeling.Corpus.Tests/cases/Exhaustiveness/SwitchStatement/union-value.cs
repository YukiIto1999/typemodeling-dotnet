// default 節が無く全ての case を扱う union の Value の switch 文
// C# 15 の union への switch 文への移行
//@ prints cat,dog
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
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog()));
}
//# form ExhaustiveSwitchStatement
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        var text = "";
        switch (pet.Value)
        {
            case Cat _:
                text = "cat";
                break;
            case Dog _:
                text = "dog";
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
        switch (pet)
        {
            case Cat _:
                text = "cat";
                break;
            case Dog _:
                text = "dog";
                break;
        }

        return text;
    }
}
