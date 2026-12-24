// コンストラクタにだけ付く属性を case のコンストラクタに保ち partial void Case の case も公開のコンストラクタにする union の型
//@ prints cat,dog,True
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

[System.AttributeUsage(System.AttributeTargets.Constructor)]
public sealed class ConstructorOnlyAttribute : System.Attribute { }

public static class Probe
{
    public static string Run() =>
        Pet.Describe(new Pet(new Cat())) + "," + Pet.Describe(new Pet(new Dog())) + "," +
        (typeof(Pet).GetConstructor(new[] { typeof(Cat) }) is System.Reflection.ConstructorInfo constructor && constructor.IsDefined(typeof(ConstructorOnlyAttribute), false));
}
//# form CustomUnion
[Union]
public readonly struct Pet : IUnion
{
    [ConstructorOnly]
    public Pet(Cat value)
    {
        Value = value;
    }

    public Pet(Dog value)
    {
        Value = value;
    }

    public object Value { get; }

    public static string Describe(Pet pet) => pet.Value is Cat ? "cat" : "dog";
}
//# form PartialConstructorWithConstructorAttribute from CSharp14
[Union]
public partial struct Pet
{
    [ConstructorOnly]
    public partial Pet(Cat value);

    partial void Case(Dog value);

    public static string Describe(Pet pet) => pet.Value is Cat ? "cat" : "dog";
}
