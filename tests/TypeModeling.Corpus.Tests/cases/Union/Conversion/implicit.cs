// case の値は union と、struct の union の Nullable へ暗黙に変換され、その case の作成の member を呼ぶ
//@ prints cat,dog
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}
//# shared language
public sealed class Cat { }
public sealed class Dog { }

public union Pet(Cat, Dog);
//# form ImplicitConversion
public static class Probe
{
    public static string Run()
    {
        Pet pet = new Cat();
        Pet? maybe = new Dog();
        return Name(pet) + "," + Name(maybe.Value);
    }

    private static string Name(Pet pet) => pet.Value is Cat ? "cat" : "dog";
}
