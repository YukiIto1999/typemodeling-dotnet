// 生成された WithX を連ねた更新と、record の with 式は、元の値を保ち、名前を挙げた property だけを変えた複製を作る
//@ prints Point { Size = 1, Name = a };Point { Size = 2, Name = b }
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
//# form WithMethods
[TypeModeling.Domain.Equatable]
public sealed partial class Point
{
    public int Size { get; }
    public string Name { get; }
    public Point(int size, string name) { Size = size; Name = name; }
}

public static class Probe
{
    public static string Run()
    {
        var original = new Point(1, "a");
        var changed = original.WithSize(2).WithName("b");
        return original + ";" + changed;
    }
}
//# form WithExpression
public sealed record Point(int Size, string Name);

public static class Probe
{
    public static string Run()
    {
        var original = new Point(1, "a");
        var changed = original with { Size = 2, Name = "b" };
        return original + ";" + changed;
    }
}
