// 層の内側の単独の case null: は、どの case も null を取らない union なら入れ子の pattern の中で { Value: null } に包んで同じ値に当たる
//@ prints nobody,number 2,paw,error
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

public readonly struct Paw { }

public sealed class Error { }

[Union]
public partial struct Pet
{
    partial void Case(int value);
    partial void Case(Paw value);
}

public sealed class Adopted
{
    public Adopted(Pet pet) { Pet = pet; }

    public Pet Pet { get; }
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
        string.Join(
            ",",
            new[]
            {
                new Outcome(new Adopted((new Pet[1])[0])),
                new Outcome(new Adopted(new Pet(2))),
                new Outcome(new Adopted(new Pet(new Paw()))),
                new Outcome(new Error()),
            }.Select(Describe));
}
//# shared language
using System.Linq;

public readonly struct Paw { }

public sealed class Error { }

public union Pet(int, Paw);

public sealed class Adopted
{
    public Adopted(Pet pet) { Pet = pet; }

    public Pet Pet { get; }
}

public union Outcome(Adopted, Error);

public static partial class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            new[]
            {
                new Outcome(new Adopted((new Pet[1])[0])),
                new Outcome(new Adopted(new Pet(2))),
                new Outcome(new Adopted(new Pet(new Paw()))),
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
                    case null:
                        text = "nobody";
                        break;
                    case int n:
                        text = "number " + n;
                        break;
                    case Paw _:
                        text = "paw";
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
            case Adopted { Pet: { Value: null } }:
                text = "nobody";
                break;
            case Adopted { Pet: int n }:
                text = "number " + n;
                break;
            case Adopted { Pet: Paw _ }:
                text = "paw";
                break;
            case Error _:
                text = "error";
                break;
        }

        return text;
    }
}
