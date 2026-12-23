// 別の assembly の [Closed] の class もその assembly の派生の集合での網羅
//@ requires CSharp8
//@ prints circle,square
//# shared
public static class Probe
{
    public static string Run() => Describe(new Circle()) + "," + Describe(new Square());

    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle _ => "circle",
            Square _ => "square",
        };
}
//# form ClosedAttribute
//# library
[TypeModeling.Domain.Closed]
public abstract class Shape { }
public sealed class Circle : Shape { }
public sealed class Square : Shape { }
