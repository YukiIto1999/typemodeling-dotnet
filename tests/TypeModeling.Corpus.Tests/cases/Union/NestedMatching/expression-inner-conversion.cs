// 内側の switch 式の型への変換で値の型が変わる arm を持つ層の一つの入れ子の pattern への不変換
//@ requires CSharp8
//@ prints Int64 1,Int64 2,String none
//@ no-migration InnerConversion 内側で long になる 1 が外側で int のまま object になる入れ子の pattern への TYPMOD306 の不報告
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
    public Adopted(Pet pet) { Pet = pet; }

    public Pet Pet { get; }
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
                new Outcome(new Adopted(new Pet(new Cat()))),
                new Outcome(new Adopted(new Pet(new Dog()))),
                new Outcome(new Error()),
            }.Select(outcome => Describe(outcome).GetType().Name + " " + Describe(outcome)));
}
//# shared language
using System.Linq;

public sealed class Cat { }

public sealed class Dog { }

public union Pet(Cat, Dog);

public sealed class Adopted
{
    public Adopted(Pet pet) { Pet = pet; }

    public Pet Pet { get; }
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
                new Outcome(new Adopted(new Pet(new Cat()))),
                new Outcome(new Adopted(new Pet(new Dog()))),
                new Outcome(new Error()),
            }.Select(outcome => Describe(outcome).GetType().Name + " " + Describe(outcome)));
}
//# form LayeredMatching
public static partial class Probe
{
    private static object Describe(Outcome outcome) =>
        outcome.Value switch
        {
            Adopted adopted => adopted.Pet.Value switch
            {
                Cat _ => 1,
                Dog _ => 2L,
                _ => 0L,
            },
            _ => "none",
        };
}
//# form NestedUnionPattern
public static partial class Probe
{
    private static object Describe(Outcome outcome) =>
        outcome.Value switch
        {
            Adopted adopted => adopted.Pet.Value switch
            {
                Cat _ => 1,
                Dog _ => 2L,
                _ => 0L,
            },
            _ => "none",
        };
}
