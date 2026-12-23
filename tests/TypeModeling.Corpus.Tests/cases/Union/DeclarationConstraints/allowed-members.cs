// union の宣言は static の field、複数の引数のコンストラクタ(this(...) で生成のコンストラクタへ委ねる)、method を持てる
//@ prints cat,dog
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

public static class Probe
{
    public static string Run() => Pet.Name(Pet.Adopt("cat")) + "," + Pet.Name(new Pet(new Dog(), "rex"));
}
//# form CaseDeclaration
[Union]
public partial struct Pet
{
    private static readonly string[] Names = { "cat", "dog" };

    partial void Case(Cat value);
    partial void Case(Dog value);

    public Pet(Dog value, string name)
        : this(value) { }

    public static Pet Adopt(string kind) => kind == Names[0] ? new Pet(new Cat()) : new Pet(new Dog());

    public static string Name(Pet pet) => pet.Value is Cat ? Names[0] : Names[1];
}
//# form UnionDeclaration
public union Pet(Cat, Dog)
{
    private static readonly string[] Names = { "cat", "dog" };

    public Pet(Dog value, string name)
        : this(value) { }

    public static Pet Adopt(string kind) => kind == Names[0] ? new Pet(new Cat()) : new Pet(new Dog());

    public static string Name(Pet pet) => pet.Value is Cat ? Names[0] : Names[1];
}
