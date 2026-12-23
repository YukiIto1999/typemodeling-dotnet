// 言語の union の宣言も、UnionAttribute と IUnion を書かずに属性と IUnion を持つ
//@ requires CSharp15
//@ prints cat,dog,True
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }

public static partial class Probe
{
    public static string Run() => Read(new Pet(new Cat())) + "," + Read(new Pet(new Dog())) + "," + typeof(Pet).IsDefined(typeof(UnionAttribute), false);

    private static string Read(IUnion union) => union.Value is Cat ? "cat" : "dog";
}
//# form RecognizedByName
public union Pet(Cat, Dog);
