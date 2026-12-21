// 宣言を言語の union に移しても、全ての case の後の null の arm は到達できる(plan.md A5 の 1 つ目)
//@ requires CSharp15
//@ prints cat,dog,none
//# shared
public sealed class Cat { }
public sealed class Dog { }

public union Pet(Cat, Dog);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog())) + "," + Describe(default(Pet));
}
//# form ValueNullArm
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet.Value switch
        {
            Cat c => "cat",
            Dog d => "dog",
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
            Dog d => "dog",
            null => "none", // #null
        };
}
