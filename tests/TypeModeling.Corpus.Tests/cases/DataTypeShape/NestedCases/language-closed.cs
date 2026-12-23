// C# 15 の closed で宣言した class の直下の partial の class も generator による基底の補完での case
//@ requires CSharp15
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
public closed partial class Shape
{
    public partial class Circle { }

    public partial class Square { }
}
