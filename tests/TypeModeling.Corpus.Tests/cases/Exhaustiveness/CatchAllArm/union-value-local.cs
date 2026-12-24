// 書き込まないローカルに受けた union の Value の照合でも case を挙げずに残りを受ける節への TYPMOD021 の報告
//@ enable TYPMOD021
//@ expect TYPMOD021 #catch-all
//@ prints cat,other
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
//# form CatchAllArm
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        var value = pet.Value;
        switch (value)
        {
            case Cat _:
                return "cat";
            default: // #catch-all
                return "other";
        }
    }
}
