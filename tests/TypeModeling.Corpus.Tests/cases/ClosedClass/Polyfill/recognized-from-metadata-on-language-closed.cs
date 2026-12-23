// 閉じた class の metadata の IsClosedTypeAttribute と参照する assembly でのその派生の集合での網羅
// BCL に属性の無い実行時では generator による internal の IsClosedTypeAttribute(netstandard2.0 では CompilerFeatureRequiredAttribute も)の出力
//@ requires CSharp15
//@ prints circle,square,True
//@ differs prints 言語の closed だけが metadata に IsClosedTypeAttribute を出しその有無を足して確かめる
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
