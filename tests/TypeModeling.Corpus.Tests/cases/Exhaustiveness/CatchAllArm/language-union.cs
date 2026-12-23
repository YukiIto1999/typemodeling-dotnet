// TYPMOD021 は言語の union と、.Value を通さない照合にも効く(plan.md A5 の 4 つ目)
//@ requires CSharp15
//@ enable TYPMOD021
//@ expect TYPMOD021 #catch-all
//@ prints cat,other
//# shared
public sealed class Cat { }
public sealed class Dog { }

public union Pet(Cat, Dog);

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog()));
}
//# form CatchAllArm
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet switch
        {
            Cat c => "cat",
            _ => "other", // #catch-all
        };
}
