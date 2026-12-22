// readonly でない record struct の位置引数は set を持つ property になるので、union の case 型では警告し、readonly record struct は通る
//@ requires CSharp10
//@ expect TYPMOD030 #mutable-positional
//# shared
using System.Runtime.CompilerServices;

#if NETSTANDARD2_0
namespace System.Runtime.CompilerServices
{
    // netstandard2.0 は init が求める IsExternalInit を持たないので、利用側の polyfill を置く
    internal static class IsExternalInit
    {
    }
}
#endif
//# form ReadOnlyMembers
public record struct Point(int X); // #mutable-positional

public readonly record struct Size(int Width);

[Union]
public partial struct Mark
{
    partial void Case(Point value);
    partial void Case(Size value);
}
