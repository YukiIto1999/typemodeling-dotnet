// 照合する構築を基底型に持つ構築が無い派生の網羅に数えない扱い
//@ requires CSharp8
//@ prints one,one,many
//# shared
public sealed class One<T> : Shape<T> { }
public sealed class Many<T> : Shape<T[]> { }

public static class Probe
{
    public static string Run() => Describe(new One<string>()) + "," + DescribeArray(new One<int[]>()) + "," + DescribeArray(new Many<int>());

    private static string Describe(Shape<string> shape) =>
        shape switch
        {
            One<string> _ => "one",
        };

    private static string DescribeArray(Shape<int[]> shape) =>
        shape switch
        {
            One<int[]> _ => "one",
            Many<int> _ => "many",
        };
}
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract class Shape<T> { }
//# form ClosedModifier
public closed class Shape<T> { }
