// union の宣言は文書化の comment、属性、readonly、型引数と制約、interface、入れ子の型の case 型を持てる
//@ prints pair,leaf,True,pair
//# shared
using System;
using System.Runtime.CompilerServices;

public sealed class Pair<T> { }

[AttributeUsage(AttributeTargets.Struct)]
public sealed class TagAttribute : Attribute { }

public interface INamed
{
    string Name();
}

public static class Probe
{
    public static string Run()
    {
        var pair = new Pet<int>(new Pair<int>());
        var leaf = new Pet<int>(new Pet<int>.Leaf());
        return pair.Name() + "," + leaf.Name() + "," + typeof(Pet<int>).IsDefined(typeof(TagAttribute), false) + "," + ((INamed)pair).Name();
    }
}
//# form CaseDeclaration
/// <summary>対か葉</summary>
[Tag, Union]
public readonly partial struct Pet<T> : INamed
    where T : struct
{
    /// <summary>葉</summary>
    public sealed class Leaf { }

    /// <summary>対の case</summary>
    partial void Case(Pair<T> value);

    /// <summary>葉の case</summary>
    partial void Case(Leaf value);

    /// <summary>case の名前</summary>
    public string Name() => Value is Pair<T> ? "pair" : "leaf";
}
//# form UnionDeclaration
/// <summary>対か葉</summary>
[Tag]
public readonly partial union Pet<T>(Pair<T>, Pet<T>.Leaf) : INamed
    where T : struct
{
    /// <summary>葉</summary>
    public sealed class Leaf { }

    /// <summary>case の名前</summary>
    public string Name() => Value is Pair<T> ? "pair" : "leaf";
}
