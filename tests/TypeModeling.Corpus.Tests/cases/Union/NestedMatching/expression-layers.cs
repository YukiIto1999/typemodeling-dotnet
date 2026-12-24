// 層の arm の内側の arm ごとの一つの入れ子の pattern の arm への書き換え
// 内側の when のそのままと外側の変数を使う arm だけの変数の束縛
//@ requires CSharp8
//@ prints cat Tama by Bob,dog of Ann,other of Bob,fostered cat,fostered,error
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
    private static string Describe(Outcome outcome) =>
        outcome.Value switch
        {
            Adopted adopted => adopted.Pet.Value switch
            {
                Cat c => "cat " + c.Name + " by " + adopted.Owner,
                Dog _ when adopted.Owner == "Ann" => "dog of Ann",
                _ => "other of " + adopted.Owner,
            },
            Fostered fostered => fostered.Pet.Value switch
            {
                Cat c => "fostered cat",
                _ => "fostered",
            },
            Error _ => "error",
        };
}
//# form NestedUnionPattern
public static partial class Probe
{
    private static string Describe(Outcome outcome) =>
        outcome switch
        {
            Adopted(Cat c) adopted => "cat " + c.Name + " by " + adopted.Owner,
            Adopted(Dog _) adopted when adopted.Owner == "Ann" => "dog of Ann",
            Adopted(_) adopted => "other of " + adopted.Owner,
            Fostered { Pet: Cat c } => "fostered cat",
            Fostered { Pet: _ } => "fostered",
            Error _ => "error",
        };
}
