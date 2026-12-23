// null を取りうる case 型を持つ union で、全ての case を扱っても null を扱わない照合は警告する(plan.md A5 の 2 つ目)
//@ requires CSharp8
//@ expect CS8655 #switch
//@ prints cat,dog
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

[Union]
public partial struct Pet
{
    partial void Case(Cat? value);
    partial void Case(Dog value);
}

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog()));
}
//# shared language
public sealed class Cat { }
public sealed class Dog { }

public union Pet(Cat?, Dog);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog()));
}
//# form ValueNullArm
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet.Value switch // #switch
        {
            Cat c => "cat",
            Dog d => "dog",
        };
}
//# form UnionNullArm
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet switch // #switch
        {
            Cat c => "cat",
            Dog d => "dog",
        };
}
