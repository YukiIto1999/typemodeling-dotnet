// 外側の後の節が内側の switch 文に合わない値に合いうる層の一つの入れ子の pattern への不変換
// default 節の無い内側の文の case の欠けへの TYPMOD033 の報告
//@ expect TYPMOD033 #inner
//@ no-migration FallThroughLaterSection 内側に合わない Dog が外側の default に進む入れ子の pattern への TYPMOD306 の不報告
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
                switch (adopted.Pet.Value) // #inner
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
                switch (adopted.Pet.Value) // #inner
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
