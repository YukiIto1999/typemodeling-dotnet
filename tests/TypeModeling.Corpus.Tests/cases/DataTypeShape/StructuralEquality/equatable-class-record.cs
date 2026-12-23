// get だけの property をコンストラクタで順に埋める [Equatable] の class と位置の record は、同じ等価、hash、表示を持つ
//@ prints True,True,True,True,Line { Code = a, Count = 1 }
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
        var a = new Line("a", 1);
        var b = new Line("a", 1);
        return (a == b) + "," + a.Equals((object)b) + "," + (a.GetHashCode() == b.GetHashCode()) + "," + (a != new Line("a", 2)) + "," + a;
    }
}
//# form EquatableClass
[TypeModeling.Domain.Equatable]
public sealed partial class Line
{
    public string Code { get; }
    public int Count { get; }
    public Line(string code, int count) { Code = code; Count = count; }
}
//# form Record
public sealed record Line(string Code, int Count);
