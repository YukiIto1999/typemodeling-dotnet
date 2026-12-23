// Value が null でないときだけ真の HasValue
// Value がその case 型の値のときだけ真でその値を渡す TryGetValue
// C# 15 の直接の型の pattern の同じ結果
//@ prints circle,square,False
//@ no-migration ExplicitNonBoxingCall 明示の TryGetValue の呼び出しだけで照合する
//# shared
using System.Runtime.CompilerServices;

public sealed class Circle { }
public sealed class Square { }

public static partial class Probe
{
    public static string Run() => Describe(new Shape(new Circle())) + "," + Describe(new Shape(new Square())) + "," + default(Shape).HasValue;
}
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

    public bool HasValue => _value != null;

    public bool TryGetValue(out Circle value)
    {
        value = _value as Circle;
        return value != null;
    }

    public bool TryGetValue(out Square value)
    {
        value = _value as Square;
        return value != null;
    }
}

public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        Circle circle;
        return shape.TryGetValue(out circle) ? "circle" : "square";
    }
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

    public bool HasValue => _value != null;

    public bool TryGetValue(out Circle? value)
    {
        value = _value as Circle;
        return value != null;
    }

    public bool TryGetValue(out Square? value)
    {
        value = _value as Square;
        return value != null;
    }
}

public static partial class Probe
{
    private static string Describe(Shape shape) => shape.TryGetValue(out Circle? circle) ? "circle" : "square";
}
//# form DirectMatch from CSharp15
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

    public bool HasValue => _value != null;

    public bool TryGetValue(out Circle? value)
    {
        value = _value as Circle;
        return value != null;
    }

    public bool TryGetValue(out Square? value)
    {
        value = _value as Square;
        return value != null;
    }
}

public static partial class Probe
{
    private static string Describe(Shape shape) => shape is Circle ? "circle" : "square";
}
