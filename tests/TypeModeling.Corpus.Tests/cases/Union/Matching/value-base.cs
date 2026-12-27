// 基底の union の base.Value への照合のままの残り
// 理由: base を単独の式に書けない union への照合
//@ requires CSharp8
//@ prints circle,other
//@ no-migration BaseValue base.Value への照合は Value への照合のまま前の形と後の形が同じ
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

public sealed class Circle { }

public sealed class Square { }

[Union]
public class Shape : IUnion
{
    public Shape(Circle value) { Value = value; }

    public Shape(Square value) { Value = value; }

    public object? Value { get; }
}

public sealed partial class Drawing : Shape
{
    public Drawing(Circle value) : base(value) { }

    public Drawing(Square value) : base(value) { }
}

public static class Probe
{
    public static string Run() =>
        string.Join(",", new[] { new Drawing(new Circle()), new Drawing(new Square()) }.Select(drawing => drawing.Describe()));
}
//# form ValueMatching
public sealed partial class Drawing
{
    public string Describe() => base.Value is Circle ? "circle" : "other";
}
//# form UnionMatching
public sealed partial class Drawing
{
    public string Describe() => base.Value is Circle ? "circle" : "other";
}
