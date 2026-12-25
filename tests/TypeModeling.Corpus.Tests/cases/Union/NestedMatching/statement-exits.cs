// 全ての節が switch の外へ抜ける break の無い内側の switch 文の層の一つの入れ子の pattern への書き換え
// null の値だけが進む内側の default の展開した最後の節への配置
//@ prints cat Tama,dog,error
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

public sealed class Cat
{
    public Cat(string name) { Name = name; }

    public string Name { get; }
}

public sealed class Dog { }

public sealed class Error { }

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}

public sealed class Adopted
{
    public Adopted(Pet pet) { Pet = pet; }

    public Pet Pet { get; }

    public void Deconstruct(out Pet pet) => pet = Pet;
}

[Union]
public partial struct Outcome
{
    partial void Case(Adopted value);
    partial void Case(Error value);
}

public static partial class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            new[]
            {
                new Outcome(new Adopted(new Pet(new Cat("Tama")))),
                new Outcome(new Adopted(new Pet(new Dog()))),
                new Outcome(new Error()),
            }.Select(Describe));
}
//# shared language
using System.Linq;

public sealed class Cat
{
    public Cat(string name) { Name = name; }

    public string Name { get; }
}

public sealed class Dog { }

public sealed class Error { }

public union Pet(Cat, Dog);

public sealed class Adopted
{
    public Adopted(Pet pet) { Pet = pet; }

    public Pet Pet { get; }

    public void Deconstruct(out Pet pet) => pet = Pet;
}

public union Outcome(Adopted, Error);

public static partial class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            new[]
            {
                new Outcome(new Adopted(new Pet(new Cat("Tama")))),
                new Outcome(new Adopted(new Pet(new Dog()))),
                new Outcome(new Error()),
            }.Select(Describe));
}
//# form LayeredMatching
public static partial class Probe
{
    private static string Describe(Outcome outcome)
    {
        switch (outcome.Value)
        {
            case Adopted adopted:
                switch (adopted.Pet.Value)
                {
                    case Cat c:
                        return "cat " + c.Name;
                    case Dog _:
                        return "dog";
                    default:
                        return "no pet";
                }
            case Error _:
                return "error";
            default:
                return "nothing";
        }
    }
}
//# form NestedUnionPattern
public static partial class Probe
{
    private static string Describe(Outcome outcome)
    {
        switch (outcome)
        {
            case Adopted(Cat c):
                return "cat " + c.Name;
            case Adopted(Dog _):
                return "dog";
            case Adopted:
                return "no pet";
            case Error _:
                return "error";
            default:
                return "nothing";
        }
    }
}
