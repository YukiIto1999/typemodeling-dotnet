// 使う場所から使えない派生があるときの使える派生だけを扱う default 節の無い switch 文の TYPMOD033 の報告
//@ expect TYPMOD033 #switch
//# shared
public sealed class Circle : Shape { }

public static class Probe
{
    public static string Run() => Describe(new Circle());

    private static string Describe(Shape shape)
    {
        var text = "";
        switch (shape) // #switch
        {
            case Circle _:
                text = "circle";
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
