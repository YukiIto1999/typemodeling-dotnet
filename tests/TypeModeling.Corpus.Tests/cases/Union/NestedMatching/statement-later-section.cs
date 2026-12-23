// 内側の switch 文に合わない値は外側の switch を抜けるので、外側の後の節がその値に合いうる層は一つの入れ子の pattern にしない
//@ prints cat,none,other
//@ no-migration FallThroughLaterSection 一つの入れ子の pattern にすると、内側に合わない Dog が外側の default に進むので、TYPMOD306 は報告しない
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
            }.Select(Describe));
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
            }.Select(Describe));
}
//# form LayeredValueMatching
public static partial class Probe
{
    private static string Describe(Outcome outcome)
    {
        var text = "none";
        switch (outcome.Value)
        {
            case Adopted adopted:
                switch (adopted.Pet.Value)
                {
                    case Cat c:
                        text = "cat";
                        break;
                }

                break;
            default:
                text = "other";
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
        var text = "none";
        switch (outcome.Value)
        {
            case Adopted adopted:
                switch (adopted.Pet.Value)
                {
                    case Cat c:
                        text = "cat";
                        break;
                }

                break;
            default:
                text = "other";
                break;
        }

        return text;
    }
}
