// 宣言だけを言語の union に移し .Value の照合を残しても、全ての case 型を扱う照合は網羅である(plan.md A5 の 3 つ目)
//@ requires CSharp15
//@ prints cat,dog
//# shared
public sealed class Cat { }
public sealed class Dog { }

public union Pet(Cat, Dog);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog()));
}
//# form ValueMatching
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet.Value switch
        {
            Cat c => "cat",
            Dog d => "dog",
        };
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet switch
        {
            Cat c => "cat",
            Dog d => "dog",
        };
}
