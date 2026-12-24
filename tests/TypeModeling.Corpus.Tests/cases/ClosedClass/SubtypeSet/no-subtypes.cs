// 派生の無い閉じた class の空の switch 式の網羅でない扱い
//@ requires CSharp8
//@ expect CS8509 #empty
//# shared
public static class Shapes
{
    public static string Describe(Shape shape) =>
        shape switch // #empty
        {
        };
}
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract class Shape { }
//# form ClosedModifier
public closed class Shape { }
