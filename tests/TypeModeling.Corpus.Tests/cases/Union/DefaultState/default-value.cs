// default が case を持たない union の struct の default と引数なしの構築で値を作れない形
//@ expect TYPMOD015 #default
//@ expect TYPMOD015 #parameterless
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
    public static Pet Empty() => default(Pet); // #default

    public static Pet Blank() => new Pet(); // #parameterless
}
