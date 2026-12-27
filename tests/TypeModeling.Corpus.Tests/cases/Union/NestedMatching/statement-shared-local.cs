// 内側の節の間で共有する局所変数を持つ層の一つの入れ子の pattern への不変換
// 理由: 節ごとの block に分けた後の他の節の局所変数への参照の error
//@ prints cat,dog,error
//@ no-migration UnwritableExpansion 内側の Dog の節が Cat の節の局所変数を使う層への TYPMOD306 の不報告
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
    private static string Describe(Outcome outcome)
    {
        switch (outcome.Value)
        {
            case Adopted adopted:
                switch (adopted.Pet.Value)
                {
                    case Cat c:
                        string name;
                        name = "cat";
                        return name;
                    case Dog d:
                        name = "dog";
                        return name;
                }

                break;
            case Error e:
                return "error";
        }

        return "none";
    }
}
//# form NestedUnionPattern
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
                        string name;
                        name = "cat";
                        return name;
                    case Dog d:
                        name = "dog";
                        return name;
                }

                break;
            case Error e:
                return "error";
        }

        return "none";
    }
}
