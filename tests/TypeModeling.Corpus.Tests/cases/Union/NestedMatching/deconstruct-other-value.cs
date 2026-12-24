// 外側の case 型の Deconstruct が member と違う値を返すときの層の位置の pattern でなく member の property pattern への書き換えと同じ値への当たり
//@ requires CSharp8
//@ prints cat,dog,error
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

public sealed class Cat { }

public sealed class Dog { }

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}

public sealed class Adopted
{
    public Adopted(Pet pet, Pet previous)
    {
        Pet = pet;
        Previous = previous;
    }

    public Pet Pet { get; }

    public Pet Previous { get; }

    public void Deconstruct(out Pet pet) => pet = Previous;
}

public sealed class Error { }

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
                new Outcome(new Adopted(new Pet(new Cat()), new Pet(new Dog()))),
                new Outcome(new Adopted(new Pet(new Dog()), new Pet(new Cat()))),
                new Outcome(new Error()),
            }.Select(Describe));
}
//# shared language
using System.Linq;

public sealed class Cat { }

public sealed class Dog { }

public union Pet(Cat, Dog);

public sealed class Adopted
{
    public Adopted(Pet pet, Pet previous)
    {
        Pet = pet;
        Previous = previous;
    }

    public Pet Pet { get; }

    public Pet Previous { get; }

    public void Deconstruct(out Pet pet) => pet = Previous;
}

public sealed class Error { }

public union Outcome(Adopted, Error);

public static partial class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            new[]
            {
                new Outcome(new Adopted(new Pet(new Cat()), new Pet(new Dog()))),
                new Outcome(new Adopted(new Pet(new Dog()), new Pet(new Cat()))),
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
                Cat c => "cat",
                Dog d => "dog",
            },
            Error e => "error",
        };
}
//# form NestedUnionPattern
public static partial class Probe
{
    private static string Describe(Outcome outcome) =>
        outcome switch
        {
            Adopted { Pet: Cat c } => "cat",
            Adopted { Pet: Dog d } => "dog",
            Error e => "error",
        };
}
