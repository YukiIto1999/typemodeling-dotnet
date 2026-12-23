// 書き込まないローカルに受けた union の Value の switch 文も、Value への switch 文と同じく case の欠けを TYPMOD033 が報告する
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
        var value = pet.Value;
        var text = "";
        switch (value) // #switch
        {
            case Cat _:
                text = "cat";
                break;
        }

        return text;
    }
}
