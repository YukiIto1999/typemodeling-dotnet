// どの case 型とも互換でない型を確かめる pattern の Value への照合のままの残り
// 理由: C# 15 の union への照合では { Value: p } に包んでも誤りの pattern
//@ prints other,other
//@ no-migration IncompatibleTypePattern 互換でない型の pattern を持つ照合は Value への照合のまま前の形と後の形が同じ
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

public static partial class Probe
{
    public static string Run() => string.Join(",", new[] { new Pet(new Cat()), new Pet(new Dog()) }.Select(Describe));
}
//# shared language
using System.Linq;

public sealed class Cat { }

public sealed class Dog { }

public union Pet(Cat, Dog);

public static partial class Probe
{
    public static string Run() => string.Join(",", new[] { new Pet(new Cat()), new Pet(new Dog()) }.Select(Describe));
}
//# form ValueMatching
public static partial class Probe
{
    private static string Describe(Pet pet) => pet.Value is string ? "string" : "other";
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Pet pet) => pet.Value is string ? "string" : "other";
}
