// 前処理の指示を含む層の一つの入れ子の pattern への不変換
//@ requires CSharp8
//@ prints cat,dog,error
//@ no-migration DirectiveInLayer 対の片方だけが残る #if を含む層への TYPMOD306 の不報告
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
//# form LayeredMatching
public static partial class Probe
{
    private static string Describe(Outcome outcome) =>
        outcome.Value switch
        {
            Adopted adopted => adopted.Pet.Value switch
            {
#if LOUD
                Cat _ => "CAT",
#else
                Cat _ => "cat",
#endif
                Dog _ => "dog",
                _ => "null",
            },
            _ => "error",
        };
}
//# form NestedUnionPattern
public static partial class Probe
{
    private static string Describe(Outcome outcome) =>
        outcome.Value switch
        {
            Adopted adopted => adopted.Pet.Value switch
            {
#if LOUD
                Cat _ => "CAT",
#else
                Cat _ => "cat",
#endif
                Dog _ => "dog",
                _ => "null",
            },
            _ => "error",
        };
}
