// 層の節の内側の節ごとの一つの入れ子の pattern の節への書き換え
// 層の最後の内側の default と外側の変数を使う節だけの変数の束縛
// block に入る節の局所変数
//@ prints cat Tama by Bob,dog of Ann,other of Bob,fostered cat,fostered dog,error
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
    public Adopted(Pet pet, string owner)
    {
        Pet = pet;
        Owner = owner;
    }

    public Pet Pet { get; }

    public string Owner { get; }

    public void Deconstruct(out Pet pet) => pet = Pet;
}

public sealed class Fostered
{
    public Fostered(Pet pet) { Pet = pet; }

    public Pet Pet { get; }
}

[Union]
public partial struct Outcome
{
    partial void Case(Adopted value);
    partial void Case(Fostered value);
    partial void Case(Error value);
}

public static partial class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            new[]
            {
                new Outcome(new Adopted(new Pet(new Cat("Tama")), "Bob")),
                new Outcome(new Adopted(new Pet(new Dog()), "Ann")),
                new Outcome(new Adopted(new Pet(new Dog()), "Bob")),
                new Outcome(new Fostered(new Pet(new Cat("Mi")))),
                new Outcome(new Fostered(new Pet(new Dog()))),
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
    public Adopted(Pet pet, string owner)
    {
        Pet = pet;
        Owner = owner;
    }

    public Pet Pet { get; }

    public string Owner { get; }

    public void Deconstruct(out Pet pet) => pet = Pet;
}

public sealed class Fostered
{
    public Fostered(Pet pet) { Pet = pet; }

    public Pet Pet { get; }
}

public union Outcome(Adopted, Fostered, Error);

public static partial class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            new[]
            {
                new Outcome(new Adopted(new Pet(new Cat("Tama")), "Bob")),
                new Outcome(new Adopted(new Pet(new Dog()), "Ann")),
                new Outcome(new Adopted(new Pet(new Dog()), "Bob")),
                new Outcome(new Fostered(new Pet(new Cat("Mi")))),
                new Outcome(new Fostered(new Pet(new Dog()))),
                new Outcome(new Error()),
            }.Select(Describe));
}
//# form LayeredValueMatching
public static partial class Probe
{
    private static string Describe(Outcome outcome)
    {
        var text = "";
        switch (outcome.Value)
        {
            case Adopted adopted:
                switch (adopted.Pet.Value)
                {
                    default:
                        text = "other of " + adopted.Owner;
                        break;
                    case Cat c:
                        var name = "cat " + c.Name;
                        text = name + " by " + adopted.Owner;
                        break;
                    case Dog _ when adopted.Owner == "Ann":
                        text = "dog of Ann";
                        break;
                }

                break;
            case Fostered fostered:
                switch (fostered.Pet.Value)
                {
                    case Cat c:
                        text = "fostered cat";
                        break;
                    case Dog _:
                        text = "fostered dog";
                        break;
                }

                break;
            case Error _:
                text = "error";
                break;
        }

        return text;
    }
}
//# form NestedUnionPattern
public static partial class Probe
{
    private static string Describe(Outcome outcome)
    {
        var text = "";
        switch (outcome)
        {
            case Adopted(Cat c) adopted:
            {
                var name = "cat " + c.Name;
                text = name + " by " + adopted.Owner;
                break;
            }
            case Adopted(Dog _) adopted when adopted.Owner == "Ann":
                text = "dog of Ann";
                break;
            case Adopted adopted:
                text = "other of " + adopted.Owner;
                break;
            case Fostered { Pet: Cat c }:
                text = "fostered cat";
                break;
            case Fostered { Pet: Dog _ }:
                text = "fostered dog";
                break;
            case Error _:
                text = "error";
                break;
        }

        return text;
    }
}
