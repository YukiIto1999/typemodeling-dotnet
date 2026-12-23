// with 式の名前を挙げた member だけを変えた複製と元の値と他の member の保持
// 閉じた型として受けた値の実行時の case の型での写し
//@ requires CSharp9
//@ prints 2,a;1,a;Circle,3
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
        var circle = new Circle(1, "a");
        var updated = circle with { Size = 2 };
        Shape shape = circle;
        var copied = shape with { Size = 3 };
        return updated.Size + "," + updated.Name + ";" + circle.Size + "," + circle.Name + ";" + copied.GetType().Name + "," + copied.Size;
    }
}
//# form WithExpression
[TypeModeling.Domain.Closed]
public abstract record Shape(int Size);

public sealed record Circle(int Size, string Name) : Shape(Size);

public sealed record Square(int Size) : Shape(Size);
