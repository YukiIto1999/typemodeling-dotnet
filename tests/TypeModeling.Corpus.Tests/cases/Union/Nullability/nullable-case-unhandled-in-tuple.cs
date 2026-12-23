// 組の要素で照合する null を取りうる case 型を持つ union の Value の null を扱わない照合の警告(plan.md A5 の 2 つ目)
//@ requires CSharp8
//@ no-migration 組の要素の Value への照合は TYPMOD302 の対象でないので、TYPMOD302 は報告しない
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
    public static string Run() => Describe(new Pet(new Cat()), true) + "," + Describe(new Pet(new Dog()), false);
}
//# form ValueNullArm
public static partial class Probe
{
    private static string Describe(Pet pet, bool flag) =>
        (pet.Value, flag) switch // #switch
        {
            (Cat c, _) => "cat",
            (Dog d, _) => "dog",
        };
}
//# form UnionNullArm
public static partial class Probe
{
    private static string Describe(Pet pet, bool flag) =>
        (pet, flag) switch // #switch
        {
            (Cat c, _) => "cat",
            (Dog d, _) => "dog",
        };
}
