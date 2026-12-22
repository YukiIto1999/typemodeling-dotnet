// 補った case だけを並べた switch 式は網羅で、static の partial の class は case にならない
//@ requires CSharp8
//@ prints circle,square
//# shared
public static class Probe
{
    public static string Run() => Describe(new Shape.Circle()) + "," + Describe(new Shape.Square());

    private static string Describe(Shape shape) =>
        shape switch
        {
            Shape.Circle _ => Shape.Names.Circle,
            Shape.Square _ => Shape.Names.Square,
        };
}
//# form NestedPartialCase
[TypeModeling.Domain.Closed]
public abstract partial class Shape
{
    public partial class Circle { }

    public partial class Square { }

    public static partial class Names
    {
        public const string Circle = "circle";
        public const string Square = "square";
    }
}
