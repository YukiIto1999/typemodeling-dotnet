// union の宣言の他の partial の宣言も union で宣言する
//@ prints cat,dog
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

public static class Probe
{
    public static string Run() => new Pet(new Cat()).Name() + "," + new Pet(new Dog()).Name();
}
//# form CaseDeclaration
public partial struct Pet
{
    public string Name() => Value is Cat ? "cat" : "dog";
}

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}
//# form UnionDeclaration
public partial union Pet
{
    public string Name() => Value is Cat ? "cat" : "dog";
}

public partial union Pet(Cat, Dog);
