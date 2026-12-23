// default 節の無い switch 文が閉じた class の全ての派生を扱えば、何も報告しない
//@ no-migration NonUnionValueSubject 閉じた class の値の switch 文は Value を通さず、前の形と後の形が同じ
//@ prints circle 2,square 3
//# shared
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
//# form ExhaustiveSwitchStatement
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        var text = "";
        switch (shape)
        {
            case Circle c:
                text = "circle " + c.Radius;
                break;
            case Square s:
                text = "square " + s.Side;
                break;
        }

        return text;
    }
}
