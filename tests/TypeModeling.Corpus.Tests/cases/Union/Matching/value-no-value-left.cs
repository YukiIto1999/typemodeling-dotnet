// どの値にも合わない pattern を持つ Value への is の照合のままの残り
// 理由: union への照合では合う値の無い pattern の error
//@ requires CSharp9
//@ prints pet,pet
//@ no-migration NoValueLeft どの値にも合わない pattern を持つ照合は Value への照合のまま前の形と後の形が同じ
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
    private static string Describe(Pet pet) => pet.Value is not (Cat or Dog or null) ? "other" : "pet";
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Pet pet) => pet.Value is not (Cat or Dog or null) ? "other" : "pet";
}
