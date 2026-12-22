// union の宣言は他の partial の宣言に member を足せる。Case を複数の partial の宣言に分けた形は TYPMOD301 が報告しない
//@ prints cat,dog
//@ no-migration Case が複数の partial の宣言にまたがると、case 型の並びを置く宣言が決まらないので、TYPMOD301 は報告しない
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

public static class Probe
{
    public static string Run() => new Pet(new Cat()).Name() + "," + new Pet(new Dog()).Name();
}
//# form CaseDeclaration
[Union]
public partial struct Pet
{
    partial void Case(Cat value);
}

public partial struct Pet
{
    partial void Case(Dog value);

    public string Name() => Value is Cat ? "cat" : "dog";
}
//# form UnionDeclaration
public partial union Pet(Cat, Dog);

public partial union Pet
{
    public string Name() => Value is Cat ? "cat" : "dog";
}
