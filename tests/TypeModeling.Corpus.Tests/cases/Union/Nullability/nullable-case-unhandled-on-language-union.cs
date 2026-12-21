// 宣言を言語の union に移しても、.Value の照合は null を取りうる case 型の null の扱いを求める(plan.md A5 の 2 つ目)
//@ requires CSharp15
//@ expect CS8655 #switch
//@ prints cat,dog
//# shared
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
