// case の record は同じ case で全ての member が等しいときに等しく、hash と == は Equals と一致する
//@ prints True;True;False;False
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
//# form Record
[TypeModeling.Domain.Closed]
public abstract record Shape;

public sealed record Circle(int Radius, string Name) : Shape;

public sealed record Square(int Radius, string Name) : Shape;

public static class Probe
{
    public static string Run()
    {
        var circle = new Circle(1, "a");
        var same = new Circle(1, "a");
        Shape square = new Square(1, "a");
        return (circle == same) + ";" + (circle.GetHashCode() == same.GetHashCode()) + ";" + (circle == new Circle(2, "a")) + ";" + circle.Equals(square);
    }
}
