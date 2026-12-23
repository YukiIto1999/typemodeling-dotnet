// 使う場所から使えない派生があるときの使える派生だけの switch 式の網羅でない扱い
//@ requires CSharp8
//@ expect CS8509 #partial
//@ prints circle
//# shared
public sealed class Circle : Shape { }

public static class Probe
{
    public static string Run() => Describe(new Circle());

    private static string Describe(Shape shape) =>
        shape switch // #partial
        {
            Circle _ => "circle",
        };
}
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract class Shape
{
    private sealed class Hidden : Shape { }
}
//# form ClosedModifier
public closed class Shape
{
    private sealed class Hidden : Shape { }
}
