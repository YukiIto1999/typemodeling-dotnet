// 宣言を言語の union に移しても、全ての case の後の null の arm は null の case の値に当たり、到達できる(plan.md A5 の 1 つ目)
//@ requires CSharp15
//@ prints cat,number,none
//# shared
public sealed class Cat { }

public union Pet(Cat, int?);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(1)) + "," + Describe(new Pet((int?)null));
}
//# form ValueNullArm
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
