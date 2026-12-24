// C# 15 の union への照合に書き換えた後に残る層の一つの入れ子の pattern への書き換え
//@ requires CSharp15
//@ prints cat Tama,dog,error
//# shared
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
    private static string Describe(Outcome outcome) =>
        outcome switch
        {
            Adopted adopted => adopted.Pet switch
            {
                Cat c => "cat " + c.Name,
                Dog => "dog",
            },
            Error => "error",
        };
}
//# form NestedUnionPattern
public static partial class Probe
{
    private static string Describe(Outcome outcome) =>
        outcome switch
        {
            Adopted(Cat c) => "cat " + c.Name,
            Adopted(Dog) => "dog",
            Error => "error",
        };
}
