// union の宣言は case 型ごとの公開のコンストラクタ、Value、IUnion の実装を持ち、本体に member を足せる
//@ prints cat:True,dog:True
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

public static class Probe
{
    public static string Run() => Pet.Describe(new Pet(new Cat())) + "," + Pet.Describe(new Pet(new Dog()));

    internal static bool SameValue(IUnion union, object value) => ReferenceEquals(union.Value, value);
}
//# form CaseDeclaration
[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);

    public static string Describe(Pet pet) => (pet.Value is Cat ? "cat" : "dog") + ":" + Probe.SameValue(pet, pet.Value);
}
//# form PartialConstructorDeclaration from CSharp14
[Union]
public partial struct Pet
{
    public partial Pet(Cat value);
    public partial Pet(Dog value);

    public static string Describe(Pet pet) => (pet.Value is Cat ? "cat" : "dog") + ":" + Probe.SameValue(pet, pet.Value);
}
//# form UnionDeclaration
public union Pet(Cat, Dog)
{
    public static string Describe(Pet pet) => (pet.Value is Cat ? "cat" : "dog") + ":" + Probe.SameValue(pet, pet.Value);
}
