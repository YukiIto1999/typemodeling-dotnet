// union の値は case の値から作り、どれかの case を持つ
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
//# form CaseValueOnly
public static class Probe
{
    public static string Run() => Name(new Pet(new Cat())) + "," + Name(new Pet(new Dog()));

    private static string Name(Pet pet) => pet.Value is Cat ? "cat" : "dog";
}
