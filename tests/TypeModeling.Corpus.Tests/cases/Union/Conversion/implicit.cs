// case の値の union と struct の union の Nullable への暗黙の変換とその case の作成の member の呼び出し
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
