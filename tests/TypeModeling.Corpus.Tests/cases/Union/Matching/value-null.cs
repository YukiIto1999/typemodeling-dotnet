// どの case も null を取らない union の Value への null の照合(単独の case null: のラベルを含む)の union への照合での { Value: null } に包んだ同じ値への当たり
//@ requires CSharp8
//@ prints none,none,none,one,one,one,paw,paw,paw
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

public readonly struct Paw { }

[Union]
public partial struct Pet
{
    partial void Case(int value);
    partial void Case(Paw value);
}

public static partial class Probe
{
    public static string Run() =>
        string.Join(",", new[] { (new Pet[1])[0], new Pet(1), new Pet(new Paw()) }.SelectMany(pet => new[] { InStatement(pet), InExpression(pet), InIs(pet) }));
}
//# shared language
using System.Linq;

public readonly struct Paw { }

public union Pet(int, Paw);

public static partial class Probe
{
    public static string Run() =>
        string.Join(",", new[] { (new Pet[1])[0], new Pet(1), new Pet(new Paw()) }.SelectMany(pet => new[] { InStatement(pet), InExpression(pet), InIs(pet) }));
}
//# form ValueMatching
public static partial class Probe
{
    private static string InStatement(Pet pet)
    {
        switch (pet.Value)
        {
            case null:
                return "none";
            case int _:
                return "one";
            default:
                return "paw";
        }
    }

    private static string InExpression(Pet pet) =>
        pet.Value switch
        {
            null => "none",
            Paw _ => "paw",
            _ => "one",
        };

    private static string InIs(Pet pet) => pet.Value is null ? "none" : pet.Value is int ? "one" : "paw";
}
//# form UnionMatching
public static partial class Probe
{
    private static string InStatement(Pet pet)
    {
        switch (pet)
        {
            case { Value: null }:
                return "none";
            case int _:
                return "one";
            default:
                return "paw";
        }
    }

    private static string InExpression(Pet pet) =>
        pet switch
        {
            { Value: null } => "none",
            Paw _ => "paw",
            _ => "one",
        };

    private static string InIs(Pet pet) => pet is { Value: null } ? "none" : pet is int ? "one" : "paw";
}
