// 並べた case のラベル(9 から or pattern)は選択肢の和を扱い、網羅に数える
//@ prints round,angular,angular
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
    public static string Run() => Describe(new Circle(2)) + "," + Describe(new Square(3)) + "," + Describe(new Triangle());
}
//# form StackedAlternatives
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        switch (shape)
        {
            case Circle _:
                return "round";
            case Square _:
            case Triangle _:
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
        shape switch
        {
            Circle => "round",
            Square or Triangle => "angular",
        };
}
