// 言語の union の宣言でも default と引数なしの構築で case を持たない値を作れない形
//@ requires CSharp15
//@ expect TYPMOD015 #default
//@ expect TYPMOD015 #parameterless
//# shared
public sealed class Cat { }
public sealed class Dog { }

public union Pet(Cat, Dog);
//# form CaseValueOnly
public static class Probe
{
    public static Pet Empty() => default(Pet); // #default

    public static Pet Blank() => new Pet(); // #parameterless
}
