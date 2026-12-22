// UnionAttribute を持つ struct は、引数一つの公開のコンストラクタが case 型を定め、Value が case の値を返す union の型である
//@ prints circle,square
//# shared
using System.Runtime.CompilerServices;

public sealed class Circle { }
public sealed class Square { }

public static partial class Probe
{
    public static string Run() => Describe(new Shape(new Circle())) + "," + Describe(new Shape(new Square()));
}
//# form CustomUnion
[Union]
public readonly struct Shape : IUnion
{
    public Shape(Circle value)
    {
        Value = value;
    }

    public Shape(Square value)
    {
        Value = value;
    }

    public object Value { get; }
}

public static partial class Probe
{
    private static string Describe(Shape shape) => shape.Value is Circle ? "circle" : "square";
}
