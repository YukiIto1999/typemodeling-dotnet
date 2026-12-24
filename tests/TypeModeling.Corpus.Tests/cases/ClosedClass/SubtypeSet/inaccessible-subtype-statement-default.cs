// 使う場所から使えない派生があっても一部の case だけを扱う意図を default 節で書いた switch 文の報告の無い形
//@ prints circle
//# shared
public sealed class Circle : Shape { }

public static class Probe
{
    public static string Run() => Describe(new Circle());

    private static string Describe(Shape shape)
    {
        var text = "other";
        switch (shape)
        {
            case Circle _:
                text = "circle";
                break;
            default:
                break;
        }

        return text;
    }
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
