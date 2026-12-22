// member を持たない union の宣言は本体を持たずに ; で閉じられる
//@ prints cat,dog
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

public static class Probe
{
    public static string Run() => Name(new Pet(new Cat())) + "," + Name(new Pet(new Dog()));

    private static string Name(Pet pet) => pet.Value is Cat ? "cat" : "dog";
}
//# form CaseDeclaration
/// <summary>猫か犬</summary>
[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}
//# form UnionDeclaration
/// <summary>猫か犬</summary>
public union Pet(Cat, Dog);
