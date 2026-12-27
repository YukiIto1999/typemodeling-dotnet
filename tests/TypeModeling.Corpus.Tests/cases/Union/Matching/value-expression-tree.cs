// 式木の中の Value への照合のままの残り
// 理由: 式木の中の union への照合の error
//@ prints cat
//@ no-migration ExpressionTree 式木の中の照合は Value への照合のまま前の形と後の形が同じ
//# shared
using System;
using System.Linq;
using System.Linq.Expressions;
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
    public static string Run() => string.Join(",", new[] { new Pet(new Cat()), new Pet(new Dog()) }.AsQueryable().Where(IsCat).Select(pet => "cat"));
}
//# shared language
using System;
using System.Linq;
using System.Linq.Expressions;

public sealed class Cat { }

public sealed class Dog { }

public union Pet(Cat, Dog);

public static partial class Probe
{
    public static string Run() => string.Join(",", new[] { new Pet(new Cat()), new Pet(new Dog()) }.AsQueryable().Where(IsCat).Select(pet => "cat"));
}
//# form ValueMatching
public static partial class Probe
{
    private static Expression<Func<Pet, bool>> IsCat => pet => pet.Value is Cat;
}
//# form UnionMatching
public static partial class Probe
{
    private static Expression<Func<Pet, bool>> IsCat => pet => pet.Value is Cat;
}
