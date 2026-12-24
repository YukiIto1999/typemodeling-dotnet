// 組の要素の Value への照合の要素を union にした組への照合での書き換え
// Value の位置の pattern を union への照合と同じく書き換えた同じ値への当たり
//@ requires CSharp9
//@ prints cat on,dog off,number 3,other Dog,none
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }

public sealed class Dog
{
    public override string ToString() => "Dog";
}

public sealed class On { }

public sealed class Off { }

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
    partial void Case(int value);
}

[Union]
public partial struct Light
{
    partial void Case(On value);
    partial void Case(Off value);
}

public static partial class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            Describe(new Pet(new Cat()), new Light(new On()), 0),
            Describe(new Pet(new Dog()), new Light(new Off()), 0),
            Describe(new Pet(3), new Light(new Off()), 0),
            Describe(new Pet(new Dog()), new Light(new On()), 2),
            Describe(new Pet(1), new Light(new On()), 0));
}
//# shared language
public sealed class Cat { }

public sealed class Dog
{
    public override string ToString() => "Dog";
}

public sealed class On { }

public sealed class Off { }

public union Pet(Cat, Dog, int);

public union Light(On, Off);

public static partial class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            Describe(new Pet(new Cat()), new Light(new On()), 0),
            Describe(new Pet(new Dog()), new Light(new Off()), 0),
            Describe(new Pet(3), new Light(new Off()), 0),
            Describe(new Pet(new Dog()), new Light(new On()), 2),
            Describe(new Pet(1), new Light(new On()), 0));
}
//# form ValueMatching
public static partial class Probe
{
    private static string Describe(Pet pet, Light light, int count) =>
        (pet: pet.Value, light: light.Value, count) switch
        {
            (pet: Cat, light: On, _) => "cat on",
            (Dog, Off _, _) => "dog off",
            (int n and > 2, _, _) => "number " + n,
            (not Cat and var other, On, > 1) => "other " + other,
            _ => "none",
        };
}
//# form UnionMatching
public static partial class Probe
{
    private static string Describe(Pet pet, Light light, int count) =>
        (pet: pet, light: light, count) switch
        {
            (Cat, On, _) => "cat on",
            (Dog, Off _, _) => "dog off",
            (int n and > 2, _, _) => "number " + n,
            ({ Value: not Cat and var other }, On, > 1) => "other " + other,
            _ => "none",
        };
}
