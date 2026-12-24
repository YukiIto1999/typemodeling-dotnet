// 階層に sealed でも閉じてもいない派生があるときのどの型も実装しない interface への明示の変換
//@ prints False
//# shared
public interface IMeasurable { }

public sealed class Circle : Shape { }
public abstract class Polygon : Shape { }

public static class Probe
{
    public static string Run()
    {
        Shape shape = new Circle();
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
