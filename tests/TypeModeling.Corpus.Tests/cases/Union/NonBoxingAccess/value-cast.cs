// null でないと確かめても Value の case 型への cast による取り出しを書けない形
// 理由: 他の case での例外
// C# 15 の言語の union でも言語は cast を受け付け TYPMOD016 だけが拒む形
//@ expect TYPMOD016 #cast
//@ no-migration RejectedValueCast 前の形での error の cast
//# shared
using System.Runtime.CompilerServices;

public sealed class Circle { }
public sealed class Square { }
//# form TryGetValue
[Union]
public readonly struct Shape : IUnion
{
    private readonly object _value;

    public Shape(Circle value)
    {
        _value = value;
    }

    public Shape(Square value)
    {
        _value = value;
    }

    public object Value => _value;
}

public static class Probe
{
    public static Circle Unwrap(Shape shape) => shape.Value == null ? null : (Circle)shape.Value; // #cast
}
//# form TryGetValue from CSharp8
[Union]
public readonly struct Shape : IUnion
{
    private readonly object? _value;

    public Shape(Circle value)
    {
        _value = value;
    }

    public Shape(Square value)
    {
        _value = value;
    }

    public object? Value => _value;
}

public static class Probe
{
    public static Circle? Unwrap(Shape shape) => shape.Value == null ? null : (Circle)shape.Value; // #cast
}
//# form DirectMatch from CSharp15
public union Shape(Circle, Square);

public static class Probe
{
    public static Circle? Unwrap(Shape shape) => shape.Value == null ? null : (Circle)shape.Value; // #cast
}
