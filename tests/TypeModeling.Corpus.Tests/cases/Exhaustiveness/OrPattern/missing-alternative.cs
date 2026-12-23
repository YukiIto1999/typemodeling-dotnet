// 選択肢の和が派生を残すときの switch 文の TYPMOD025 と switch 式の CS8509 の残り
//@ expect CS8509 #switch
//@ prints round,threw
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

public sealed class Triangle : Shape { }

public static partial class Probe
{
    public static string Run() => Describe(new Circle(2)) + "," + Throwing(new Triangle());

    private static string Throwing(Shape shape)
    {
        try
        {
            return Describe(shape);
        }
        catch (InvalidOperationException)
        {
            return "threw";
        }
    }
}
//# form StackedAlternatives
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        switch (shape) // #switch
        {
            case Circle _:
                return "round";
            case Square _:
                return "angular";
            default:
                throw new InvalidOperationException();
        }
    }
}
//# form StackedAlternatives from CSharp9
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch // #switch
        {
            Circle => "round",
            Square => "angular",
        };
}
