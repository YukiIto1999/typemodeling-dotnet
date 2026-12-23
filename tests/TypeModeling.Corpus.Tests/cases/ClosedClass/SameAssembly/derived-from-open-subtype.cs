// 閉じていない派生からの派生の別の assembly への配置の許可
//@ prints Hexagon
//# shared
public sealed class Hexagon : Polygon { }

public static class Probe
{
    public static string Run()
    {
        Shape shape = new Hexagon();
        return shape.GetType().Name;
    }
}
//# form ClosedAttribute
//# library
[TypeModeling.Domain.Closed]
public abstract class Shape { }
public abstract class Polygon : Shape { }
//# form ClosedModifier
//# library
public closed class Shape { }
public abstract class Polygon : Shape { }
