// 一つの照合に書けない TryGetValue の利用を持つ値型の case の union の宣言への TryGetValue の記述
//@ prints 3,0
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }

public static class Probe
{
    public static string Run()
    {
        int count;
        new Pet(3).TryGetValue(out count);
        new Pet(new Cat()).TryGetValue(out int missing);
        return count + "," + missing;
    }
}
//# form CaseDeclaration
[Union]
public partial struct Pet
{
    partial void Case(int value);
    partial void Case(Cat value);
}
//# form UnionDeclaration
public union Pet(int, Cat)
{
    public bool TryGetValue(out int value)
    {
        if (Value is int matched)
        {
            value = matched;
            return true;
        }

        value = default;
        return false;
    }
}
