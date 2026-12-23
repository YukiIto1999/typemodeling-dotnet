// Value に当てた pattern の union への照合での書き換え
// case の値に当たるもののそのままと他の { Value: p } に包んだ同じ値への当たり
//@ requires CSharp9
//@ prints tama,long Kuro,cat,big,small 2,other 5,rest Dog
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

public sealed class Cat
{
    public Cat(string name) { Name = name; }

    public string Name { get; }
}

public sealed class Dog
{
    public override string ToString() => "Dog";
}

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
        string.Join(",", new[] { new Pet(new Cat("Tama")), new Pet(new Cat("Kuro")), new Pet(new Cat("Mi")), new Pet(20), new Pet(2), new Pet(5), new Pet(new Dog()) }.Select(Describe));
}
//# shared language
using System.Linq;

public sealed class Cat
{
    public Cat(string name) { Name = name; }

    public string Name { get; }
}

public sealed class Dog
{
    public override string ToString() => "Dog";
}

public union Pet(Cat, Dog, int);

public static partial class Probe
{
    public static string Run() =>
        string.Join(",", new[] { new Pet(new Cat("Tama")), new Pet(new Cat("Kuro")), new Pet(new Cat("Mi")), new Pet(20), new Pet(2), new Pet(5), new Pet(new Dog()) }.Select(Describe));
}
//# form ValueMatching
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet.Value switch
        {
            Cat { Name: "Tama" } => "tama",
            Cat c when c.Name.Length > 3 => "long " + c.Name,
            Cat => "cat",
            > 10 => "big",
            int n and (1 or 2) => "small " + n,
            not Dog and var other => "other " + other,
            var rest => "rest " + rest,
        };
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet switch
        {
            Cat { Name: "Tama" } => "tama",
            Cat c when c.Name.Length > 3 => "long " + c.Name,
            Cat => "cat",
            > 10 => "big",
            int n and (1 or 2) => "small " + n,
            { Value: not Dog and var other } => "other " + other,
            { Value: var rest } => "rest " + rest,
        };
}
