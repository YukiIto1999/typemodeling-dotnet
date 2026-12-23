// UnionAttribute と IUnion を書かない [Union] の使用と実行時の属性と IUnion.Value での中身の読み出し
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
[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}
