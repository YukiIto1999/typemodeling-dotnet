// 閉じた record も閉じた class と同じく派生の集合での網羅
//@ requires CSharp9
//@ prints circle,square
//# shared
public sealed record Circle : Shape;
public sealed record Square : Shape;

public static class Probe
{
    public static string Run() => Describe(new Circle()) + "," + Describe(new Square());

    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle => "circle",
            Square => "square",
        };
}
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract record Shape;
//# form ClosedModifier
public closed record Shape;
