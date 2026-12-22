// 値を持たない派生を挙げない閉じた class の照合も網羅で、CS8509 を TYPMOD101 が抑止する
//@ prints circle 2
//# shared
using TypeModeling.Domain;

[Closed]
public abstract class Shape { }

public sealed class Circle : Shape
{
    public Circle(int radius) { Radius = radius; }

    public int Radius { get; }
}

public sealed class Impossible : Shape
{
    public Impossible(Never reason) { Reason = reason; }

    public Never Reason { get; }
}

public static partial class Probe
{
    public static string Run() => Describe(new Circle(2));
}
//# form ValueSwitchWithoutNeverArm
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle c => "circle " + c.Radius,
        };
}
//# form UnionSwitchWithoutNeverArm
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle c => "circle " + c.Radius,
        };
}
