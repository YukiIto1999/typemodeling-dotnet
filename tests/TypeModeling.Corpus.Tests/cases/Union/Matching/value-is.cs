// Value への is の型の演算子と pattern は、union への is で、case の値に当たるものはそのまま、他は { Value: p } に包んで同じ値に当たる
//@ requires CSharp9
//@ prints cat Tama!,dog!,big!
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
    public static string Run() => string.Join(",", new[] { new Pet(new Cat("Tama")), new Pet(new Dog()), new Pet(7) }.Select(Describe));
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
    public static string Run() => string.Join(",", new[] { new Pet(new Cat("Tama")), new Pet(new Dog()), new Pet(7) }.Select(Describe));
}
//# form ValueMatching
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        var text = pet.Value is Cat c ? "cat " + c.Name : "";
        if (pet.Value is Dog)
            text += "dog";
        if (pet.Value is int and > 5)
            text += "big";
        if (pet.Value is not null)
            text += "!";
        return text;
    }
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        var text = pet is Cat c ? "cat " + c.Name : "";
        if (pet is Dog)
            text += "dog";
        if (pet is int and > 5)
            text += "big";
        if (pet is { Value: not null })
            text += "!";
        return text;
    }
}
