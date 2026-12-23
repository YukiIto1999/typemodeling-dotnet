// 全ての case 型を扱う照合は網羅である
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
//# shared language
public sealed class Cat { }
public sealed class Dog { }

public union Pet(Cat, Dog);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog()));
}
//# form ValueMatching
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        var name = "";
        switch (pet.Value)
        {
            case Cat c:
                name = "cat";
                break;
            case Dog d:
                name = "dog";
                break;
        }

        return name;
    }
}
//# form ValueMatching from CSharp8
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet.Value switch
        {
            Cat c => "cat",
            Dog d => "dog",
        };
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet switch
        {
            Cat c => "cat",
            Dog d => "dog",
        };
}
