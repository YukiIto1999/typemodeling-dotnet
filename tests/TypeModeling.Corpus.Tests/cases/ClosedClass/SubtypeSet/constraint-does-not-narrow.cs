// 派生の型引数の制約は網羅に数える派生を絞らない
//@ requires CSharp8
//@ expect CS8509 #constrained
//@ prints one,one
//# shared
public sealed class One<T> : Shape<T> { }
public sealed class Value<T> : Shape<T> where T : struct { }

public static class Probe
{
    public static string Run() => Describe(new One<string>()) + "," + DescribeWithBase(new One<string>());

    private static string Describe<X>(Shape<X> shape) where X : class =>
        shape switch // #constrained
        {
            One<X> _ => "one",
        };

    private static string DescribeWithBase<X>(Shape<X> shape) where X : class =>
        shape switch
        {
            One<X> _ => "one",
            Shape<X> _ => "other",
        };
}
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract class Shape<T> { }
//# form ClosedModifier
public closed class Shape<T> { }
