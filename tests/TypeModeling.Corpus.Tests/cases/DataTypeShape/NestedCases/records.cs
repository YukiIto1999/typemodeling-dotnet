// 閉じた record の直下の partial の record も case になり、位置の引数の record の等価を持つ
//@ requires CSharp9
//@ prints True;False;circle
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
        Shape shape = new Shape.Circle(1);
        return (shape == new Shape.Circle(1)) + ";" + (shape == new Shape.Square(1)) + ";" + Describe(shape);
    }

    private static string Describe(Shape shape) =>
        shape switch
        {
            Shape.Circle _ => "circle",
            Shape.Square _ => "square",
        };
}
//# form NestedPartialCase
[TypeModeling.Domain.Closed]
public abstract partial record Shape
{
    public partial record Circle(int Radius);

    public partial record Square(int Side);
}
