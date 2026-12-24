// Value への switch 文の case のラベルの union への switch 文での書き換え
// case の値に当たる定数と型のそのままと var の { Value: p } への包み
// default のそのまま
//@ prints tama,cat,one,n 3,dog
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

public sealed class Cat
{
    public Cat(string name) { Name = name; }

    public string Name { get; }
}

public sealed class Dog { }

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
    partial void Case(int value);
}

public static partial class Probe
{
    public static string Run() =>
        string.Join(",", new[] { new Pet(new Cat("Tama")), new Pet(new Cat("Mi")), new Pet(1), new Pet(3), new Pet(new Dog()) }.Select(Describe));
}
//# shared language
using System.Linq;

public sealed class Cat
{
    public Cat(string name) { Name = name; }

    public string Name { get; }
}

public sealed class Dog { }

public union Pet(Cat, Dog, int);

public static partial class Probe
{
    public static string Run() =>
        string.Join(",", new[] { new Pet(new Cat("Tama")), new Pet(new Cat("Mi")), new Pet(1), new Pet(3), new Pet(new Dog()) }.Select(Describe));
}
//# form ValueMatching
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        switch (pet.Value)
        {
            case Cat c when c.Name == "Tama":
                return "tama";
            case Cat _:
                return "cat";
            case 1:
                return "one";
            case int n:
                return "n " + n;
            case var other when other is Dog:
                return "dog";
            default:
                return "none";
        }
    }
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        switch (pet)
        {
            case Cat c when c.Name == "Tama":
                return "tama";
            case Cat _:
                return "cat";
            case 1:
                return "one";
            case int n:
                return "n " + n;
            case { Value: var other } when other is Dog:
                return "dog";
            default:
                return "none";
        }
    }
}
