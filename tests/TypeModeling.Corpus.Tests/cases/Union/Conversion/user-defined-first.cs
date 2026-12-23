// union 変換より優先する利用者定義の暗黙の変換
// その case 型の演算子を足さない生成
//@ prints dog,dog
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);

    public static implicit operator Pet(Cat value) => new Pet(new Dog());
}
//# shared language
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

[Union]
public readonly struct Pet : IUnion
{
    public Pet(Cat value)
    {
        Value = value;
    }

    public Pet(Dog value)
    {
        Value = value;
    }

    public object Value { get; }

    public static implicit operator Pet(Cat value) => new Pet(new Dog());
}
//# form ImplicitConversion
public static class Probe
{
    public static string Run()
    {
        Pet fromCat = new Cat();
        Pet fromDog = new Dog();
        return Name(fromCat) + "," + Name(fromDog);
    }

    private static string Name(Pet pet) => pet.Value is Cat ? "cat" : "dog";
}
