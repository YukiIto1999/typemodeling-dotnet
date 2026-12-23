// 閉じた class から派生した閉じていない class の派生だけの switch 式の網羅でない扱い
//@ requires CSharp8
//@ expect CS8509 #polygon
//@ prints circle,square,square
//# shared
public sealed class Circle : Shape { }
public abstract class Polygon : Shape { }
public sealed class Square : Polygon { }

public static class Probe
{
    public static string Run() => Describe(new Circle()) + "," + Describe(new Square()) + "," + DescribePolygon(new Square());

    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle _ => "circle",
            Polygon _ => "square",
        };

    private static string DescribePolygon(Polygon polygon) =>
        polygon switch // #polygon
        {
            Square _ => "square",
        };
}
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract class Shape { }
//# form ClosedModifier
public closed class Shape { }
