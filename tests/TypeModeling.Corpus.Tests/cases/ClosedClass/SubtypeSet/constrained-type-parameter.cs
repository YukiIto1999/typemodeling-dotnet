// 閉じた class に制約した型引数の照合は、閉じた class と同じ派生の集合で網羅する
//@ requires CSharp8
//@ expect CS8510 #subsumed
//# shared
public sealed class Circle : Shape { }
public sealed class Square : Shape { }

public static class Shapes
{
    public static string Describe<X>(X shape) where X : Shape =>
        shape switch
        {
            Circle _ => "circle",
            Square _ => "square",
        };

    public static string DescribeWithBase<X>(X shape) where X : Shape =>
        shape switch
        {
            Circle _ => "circle",
            Square _ => "square",
            Shape _ => "shape", // #subsumed
        };
}
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract class Shape { }
//# form ClosedModifier
public closed class Shape { }
