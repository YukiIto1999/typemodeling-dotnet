// TYPMOD021 は TypeModeling の閉じた class の照合で、case を挙げずに残りを受ける arm を報告する
//@ enable TYPMOD021
//@ expect TYPMOD021 #catch-all
//@ prints circle,other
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
    public static string Run() => Describe(new Circle(2)) + "," + Describe(new Square(3));
}
//# form CatchAllArm
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        switch (shape)
        {
            case Circle c:
                return "circle";
            default: // #catch-all
                return "other";
        }
    }
}
//# form CatchAllArm from CSharp8
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle c => "circle",
            _ => "other", // #catch-all
        };
}
