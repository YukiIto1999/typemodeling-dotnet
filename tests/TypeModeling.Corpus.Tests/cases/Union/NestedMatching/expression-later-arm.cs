// 外側の後の arm が内側の switch 式に合わない値に合いうる層の一つの入れ子の pattern への不変換
// 内側の switch 式の case の欠けへの CS8509 の残り
//@ requires CSharp8
//@ expect CS8509 #inner
//@ prints cat,threw,other
//@ no-migration FallThroughLaterSection 内側に合わない Dog が例外にならず外側の _ に進む入れ子の pattern への TYPMOD306 の不報告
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
            }.Select(Outcomes));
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
            }.Select(Outcomes));
}
//# form LayeredMatching
public static partial class Probe
{
    private static string Outcomes(Outcome outcome)
    {
        try
        {
            return Describe(outcome);
        }
        catch (System.InvalidOperationException)
        {
            return "threw";
        }
    }

    private static string Describe(Outcome outcome) =>
        outcome.Value switch
        {
            Adopted adopted => adopted.Pet.Value switch // #inner
            {
                Cat _ => "cat",
            },
            _ => "other",
        };
}
//# form NestedUnionPattern
public static partial class Probe
{
    private static string Outcomes(Outcome outcome)
    {
        try
        {
            return Describe(outcome);
        }
        catch (System.InvalidOperationException)
        {
            return "threw";
        }
    }

    private static string Describe(Outcome outcome) =>
        outcome.Value switch
        {
            Adopted adopted => adopted.Pet.Value switch // #inner
            {
                Cat _ => "cat",
            },
            _ => "other",
        };
}
