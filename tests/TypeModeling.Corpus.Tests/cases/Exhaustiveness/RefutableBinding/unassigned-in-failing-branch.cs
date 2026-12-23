// 合わなかった分岐での確定していない pattern の変数の読み出しの CS0165
//@ expect CS0165 #unassigned
//# shared
using System;
using TypeModeling.Domain;

[Closed]
public abstract class Shape { }

public sealed class Circle : Shape
{
    public Circle(int radius) { Radius = radius; }

    public int Radius { get; }
}

public sealed class Square : Shape
{
    public Square(int side) { Side = side; }

    public int Side { get; }
}

public static partial class Probe
{
    public static string Run() => Radius(new Circle(2));
}
//# form ConditionalBinding
public static partial class Probe
{
    private static string Radius(Shape shape)
    {
        if (!(shape is Circle c))
        {
            return "other " + c.Radius; // #unassigned
        }

        return "circle";
    }
}
//# form ConditionalBinding from CSharp9
public static partial class Probe
{
    private static string Radius(Shape shape)
    {
        if (shape is not Circle c)
        {
            return "other " + c.Radius; // #unassigned
        }

        return "circle";
    }
}
