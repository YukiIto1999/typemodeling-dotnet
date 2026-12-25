// 閉じた class とその中の [Equatable] の case と C# 9 の record の階層の同じ等価・hash・表示
//@ prints True,False,True,Circle { Radius = 2 },Empty { }
//# shared
#if NETSTANDARD2_0
namespace System.Runtime.CompilerServices
{
    // netstandard2.0 は init が求める IsExternalInit を持たないので、利用側の polyfill を置く
    internal static class IsExternalInit
    {
    }
}
#endif

public static class Probe
{
    public static string Run()
    {
        Shape a = new Shape.Circle(2);
        Shape b = new Shape.Circle(2);
        Shape c = new Shape.Empty();
        return a.Equals(b) + "," + a.Equals(c) + "," + (a.GetHashCode() == b.GetHashCode()) + "," + a + "," + c;
    }
}
//# form EquatableClass
[TypeModeling.Domain.Closed]
public abstract partial class Shape
{
    private Shape() { }

    [TypeModeling.Domain.Equatable]
    public partial class Circle
    {
        public int Radius { get; }
        public Circle(int radius) { Radius = radius; }
    }

    [TypeModeling.Domain.Equatable]
    public partial class Empty
    {
    }
}
//# form Record
[TypeModeling.Domain.Closed]
public abstract record Shape
{
    private Shape() { }

    public sealed record Circle(int Radius) : Shape;

    public sealed record Empty : Shape;
}
