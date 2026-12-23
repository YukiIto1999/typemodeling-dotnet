// Case を複数の partial の宣言に分けた形も、最初の Case を持つ宣言に case 型を順に並べた union の宣言に移り、他の宣言の member を保つ
//@ prints cat,dog,bird
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }
public sealed class Bird { }

public static class Probe
{
    public static string Run() => new Pet(new Cat()).Name() + "," + new Pet(new Dog()).Name() + "," + new Pet(new Bird()).Name();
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

    public string Name() => Value is Cat ? "cat" : Value is Dog ? "dog" : "bird";
}

public partial struct Pet
{
    partial void Case(Bird value);
}
//# form UnionDeclaration
public partial union Pet(Cat, Dog, Bird);

public partial union Pet
{
    public string Name() => Value is Cat ? "cat" : Value is Dog ? "dog" : "bird";
}

public partial union Pet
{
}
