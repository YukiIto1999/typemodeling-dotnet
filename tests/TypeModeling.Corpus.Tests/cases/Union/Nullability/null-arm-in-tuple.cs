// 組の要素で照合する union の Value の null を扱う照合の警告の無さ(plan.md A5 の 1 つ目)
//@ requires CSharp8
//@ prints cat,number,none
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(int? value);
}

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat()), true) + "," + Describe(new Pet(1), false) + "," + Describe(new Pet((int?)null), true);
}
//# shared language
public sealed class Cat { }

public union Pet(Cat, int?);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat()), true) + "," + Describe(new Pet(1), false) + "," + Describe(new Pet((int?)null), true);
}
//# form ValueNullArm
public static partial class Probe
{
    private static string Describe(Pet pet, bool flag) =>
        (pet.Value, flag) switch
        {
            (Cat c, _) => "cat",
            (int n, _) => "number",
            (null, _) => "none", // #null
        };
}
//# form UnionNullArm
public static partial class Probe
{
    private static string Describe(Pet pet, bool flag) =>
        (pet, flag) switch
        {
            (Cat c, _) => "cat",
            (int n, _) => "number",
            (null, _) => "none", // #null
        };
}
