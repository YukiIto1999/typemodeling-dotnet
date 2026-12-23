// 言語の union に移した宣言での組の要素の照合への null の扱いの要求(plan.md A5 の 2 つ目)
//@ requires CSharp15
//@ no-migration 組の要素の Value への照合は TYPMOD302 の対象でないので、TYPMOD302 は報告しない
//@ expect CS8655 #switch
//@ prints cat,dog
//# shared
public sealed class Cat { }
public sealed class Dog { }

public union Pet(Cat?, Dog);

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
