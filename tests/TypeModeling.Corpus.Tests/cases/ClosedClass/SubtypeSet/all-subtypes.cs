// 閉じた class の照合は派生の集合を網羅すれば網羅で、閉じた派生はその派生の集合で網羅できる
//@ requires CSharp8
//@ prints circle,square,triangle
//# shared
public sealed class Circle : Shape { }
public sealed class Square : Polygon { }
public sealed class Triangle : Polygon { }

public static class Probe
{
    public static string Run() => Describe(new Circle()) + "," + Describe(new Square()) + "," + Describe(new Triangle());

    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle _ => "circle",
            Square _ => "square",
            Triangle _ => "triangle",
        };
}
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract class Shape { }

[TypeModeling.Domain.Closed]
public abstract class Polygon : Shape { }
//# form ClosedModifier
public closed class Shape { }
public closed class Polygon : Shape { }
