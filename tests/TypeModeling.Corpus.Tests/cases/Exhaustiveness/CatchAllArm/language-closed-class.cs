// 言語の closed の class での TYPMOD021 の報告
//@ requires CSharp15
//@ enable TYPMOD021
//@ expect TYPMOD021 #catch-all
//@ prints circle,other
//# shared
public closed class Shape { }
public sealed class Circle : Shape { }
public sealed class Square : Shape { }

public static partial class Probe
{
    public static string Run() => Describe(new Circle()) + "," + Describe(new Square());
}
//# form CatchAllArm
public static partial class Probe
{
    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle c => "circle",
            _ => "other", // #catch-all
        };
}
