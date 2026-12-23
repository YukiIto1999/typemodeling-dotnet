// 宣言を言語の union に移しても、case の値は union と union の Nullable へ暗黙に変換される
//@ requires CSharp15
//@ prints cat,dog
//# shared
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
