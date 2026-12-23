// 別の assembly の入れ子の case も、その assembly が記録した派生の数と照らして網羅する
//@ requires CSharp8
//@ prints circle,square
//# shared
public static class Probe
{
    public static string Run() => Describe(new Shape.Circle()) + "," + Describe(new Shape.Square());

    private static string Describe(Shape shape) =>
        shape switch
        {
            Shape.Circle _ => "circle",
            Shape.Square _ => "square",
        };
}
//# form NestedPartialCase
//# library
[TypeModeling.Domain.Closed]
public abstract partial class Shape
{
    public partial class Circle { }

    public partial class Square { }
}
