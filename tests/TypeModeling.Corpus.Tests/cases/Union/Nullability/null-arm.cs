// 全ての case の後の null の arm は、default の union の Value(null)に当たり、到達できる(plan.md A5 の 1 つ目)
//@ prints cat,dog,none
//# shared
using System;
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}

public static partial class Probe
{
    public static string Run() => Describe(new Pet(new Cat())) + "," + Describe(new Pet(new Dog())) + "," + Describe(default(Pet));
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
            case Dog d:
                return "dog";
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
