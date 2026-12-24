// 閉じていない型の値の switch 文の C# の switch 文のままの default 節が無くても網羅を求めない形
//@ no-migration NonUnionValueSubject 閉じていない型の値の switch 文は Value を通さず前の形と後の形が同じ
//@ prints circle 2,none
//# shared
public abstract class Shape { }

public sealed class Circle : Shape
{
    public Circle(int radius) { Radius = radius; }

    public int Radius { get; }
}

public sealed class Square : Shape { }

public static partial class Probe
{
    public static string Run() => Describe(new Circle(2)) + "," + Describe(new Square());
}
//# form ExhaustiveSwitchStatement
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        var text = "none";
        switch (shape)
        {
            case Circle c:
                text = "circle " + c.Radius;
                break;
        }

        return text;
    }
}
