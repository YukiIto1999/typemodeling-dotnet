// 閉じた class は metadata に IsClosedTypeAttribute を持ち、参照する assembly はその派生の集合で網羅する
// BCL に属性の無い実行時では generator が internal の IsClosedTypeAttribute(netstandard2.0 では CompilerFeatureRequiredAttribute も)を出す
//@ requires CSharp15
//@ prints circle,square,True
//# shared
using System.Linq;

public static class Probe
{
    public static string Run() =>
        Describe(new Circle()) + "," + Describe(new Square()) + "," +
        typeof(Shape).GetCustomAttributesData().Any(attribute => attribute.AttributeType.FullName == "System.Runtime.CompilerServices.IsClosedTypeAttribute");

    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle _ => "circle",
            Square _ => "square",
        };
}
//# form ClosedModifier
//# library
public closed class Shape { }
public sealed class Circle : Shape { }
public sealed class Square : Shape { }
