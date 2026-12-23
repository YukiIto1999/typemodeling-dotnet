// 階層のどれかの型が実装する interface への明示の変換と実行時の型での成否
//@ prints True,False
//# shared
public interface IMeasurable { }

public sealed class Circle : Shape { }
public sealed class Square : Shape, IMeasurable { }

public static class Probe
{
    public static string Run() => Measurable(new Square()) + "," + Measurable(new Circle());

    private static string Measurable(Shape shape)
    {
        try
        {
            _ = (IMeasurable)shape;
            return "True";
        }
        catch (System.InvalidCastException)
        {
            return "False";
        }
    }
}
//# form ClosedHierarchyConversion
[TypeModeling.Domain.Closed]
public abstract class Shape { }
//# form ClosedHierarchyConversion from CSharp15
public closed class Shape { }
