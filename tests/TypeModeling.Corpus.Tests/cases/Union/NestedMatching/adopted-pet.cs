// 入れ子の union の値の外側の case を束縛した内側の Value の照合か C# 15 の一つの pattern での外側と内側の照合
//@ prints cat,dog,error
//# shared
using System;
using System.Runtime.CompilerServices;

public sealed class Cat { }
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
    public Adopted(Pet pet)
    {
        Pet = pet;
    }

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
        Describe(new Outcome(new Adopted(new Pet(new Cat())))) + "," + Describe(new Outcome(new Adopted(new Pet(new Dog())))) + "," + Describe(new Outcome(new Error()));
}
//# shared language
using System;

public sealed class Cat { }
public sealed class Dog { }
public sealed class Error { }

public union Pet(Cat, Dog);

public sealed class Adopted
{
    public Adopted(Pet pet)
    {
        Pet = pet;
    }

    public Pet Pet { get; }

    public void Deconstruct(out Pet pet) => pet = Pet;
}

public union Outcome(Adopted, Error);

public static partial class Probe
{
    public static string Run() =>
        Describe(new Outcome(new Adopted(new Pet(new Cat())))) + "," + Describe(new Outcome(new Adopted(new Pet(new Dog())))) + "," + Describe(new Outcome(new Error()));
}
//# form LayeredValueMatching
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
                        return "cat";
                    case Dog d:
                        return "dog";
                }

                break;
            case Error e:
                return "error";
        }

        throw new InvalidOperationException();
    }
}
//# form LayeredValueMatching from CSharp8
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
            Adopted(Cat c) => "cat",
            Adopted(Dog d) => "dog",
            Error e => "error",
        };
}
