// null を取りうる case 型を持つ union で、全ての case の後の null の arm は null の case の値に当たり、到達できる(plan.md A5 の 1 つ目)
//@ prints cat,number,none
//# shared
using System;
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
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(1)) + "," + Describe(new Pet((int?)null));
}
//# shared language
using System;

public sealed class Cat { }

public union Pet(Cat, int?);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(1)) + "," + Describe(new Pet((int?)null));
}
//# form ValueNullArm
public static partial class Probe
{
    private static string Describe(Pet pet)
    {
        switch (pet.Value)
        {
            case Cat c:
                return "cat";
            case int n:
                return "number";
            case null: // #null
                return "none";
        }

        throw new InvalidOperationException();
    }
}
//# form ValueNullArm from CSharp8
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet.Value switch
        {
            Cat c => "cat",
            int n => "number",
            null => "none", // #null
        };
}
//# form UnionNullArm
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet switch
        {
            Cat c => "cat",
            int n => "number",
            null => "none", // #null
        };
}
