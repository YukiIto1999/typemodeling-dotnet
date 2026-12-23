// 全ての派生の後の基底型の arm には到達できない
//@ requires CSharp8
//@ expect CS8510 #unreachable
//# shared
public sealed class Circle : Shape { }
public sealed class Square : Shape { }

public static class Shapes
{
    public static string Describe(Shape shape) =>
        shape switch
        {
            Circle _ => "circle",
            Square _ => "square",
            Shape _ => "shape", // #unreachable
        };
}
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract class Shape { }
//# form ClosedModifier
public closed class Shape { }
