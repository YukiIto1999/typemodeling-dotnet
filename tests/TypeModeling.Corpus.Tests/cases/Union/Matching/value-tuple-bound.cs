// 組全体を束縛する pattern を持つ組の要素の Value への照合の Value への照合のままの残り
// 理由: 要素を union にすると変わる束縛した組の型
//@ requires CSharp8
//@ no-migration TupleNotMatchedByPosition 組を束縛する pattern を持つ照合は Value への照合のまま前の形と後の形が同じ
//@ prints cat,Dog
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }

public sealed class Dog
{
    public override string ToString() => "Dog";
}

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog()));
}
//# shared language
public sealed class Cat { }

public sealed class Dog
{
    public override string ToString() => "Dog";
}

public union Pet(Cat, Dog);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog()));
}
//# form ValueMatching
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        (pet.Value, 0) switch
        {
            (Cat _, _) => "cat",
            var pair => "" + pair.Item1,
        };
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        (pet.Value, 0) switch
        {
            (Cat _, _) => "cat",
            var pair => "" + pair.Item1,
        };
}
