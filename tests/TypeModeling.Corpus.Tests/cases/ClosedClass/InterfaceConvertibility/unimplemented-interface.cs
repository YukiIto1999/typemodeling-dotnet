// 階層が全て sealed か閉じた class のときのどの型も実装しない interface への明示の変換の不可
//@ expect CS0030 #shape
//@ expect CS0030 #polygon
//# shared
public interface IMeasurable { }

public sealed class Circle : Shape { }
public sealed class Square : Polygon { }

public static class Conversions
{
    public static IMeasurable FromShape(Shape shape) => (IMeasurable)shape; // #shape

    public static IMeasurable FromPolygon(Polygon polygon) => (IMeasurable)polygon; // #polygon
}
//# form ClosedHierarchyConversion
[TypeModeling.Domain.Closed]
public abstract class Shape { }

[TypeModeling.Domain.Closed]
public abstract class Polygon : Shape { }
//# form ClosedHierarchyConversion from CSharp15
public closed class Shape { }
public closed class Polygon : Shape { }
