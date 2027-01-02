// readonly でない record struct の位置引数の set を持つ property への union の case 型での警告
// readonly record struct の通過
//@ requires CSharp10
//@ expect TYPMOD030 #mutable-positional
//# shared
using System.Runtime.CompilerServices;

#if NETSTANDARD2_0
namespace System.Runtime.CompilerServices
{
    // init が求め netstandard2.0 に無い IsExternalInit の利用側の polyfill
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
