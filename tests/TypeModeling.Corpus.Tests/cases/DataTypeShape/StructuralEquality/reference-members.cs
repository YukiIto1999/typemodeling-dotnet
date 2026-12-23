// 配列と、Equals を上書きせず IEquatable も持たない class の member は参照で比べるので、case の record は同じ内容でも等しくならず、警告する。値を持たない Never の member は null しか持てないので警告しない
//@ expect TYPMOD031 #array
//@ expect TYPMOD031 #class
//@ expect TYPMOD031 #union-case
//# shared
using System.Collections.Generic;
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

public sealed class Tag
{
}

public sealed class Name : System.IEquatable<Name>
{
    public bool Equals(Name? other) => other is not null;

    public override bool Equals(object? obj) => obj is Name;

    public override int GetHashCode() => 0;
}
//# form Record
[TypeModeling.Domain.Closed]
public abstract record Shape;

public sealed record Polygon(int[] Points) : Shape; // #array

public sealed record Tagged(Tag Label, Name Title, string Text, Shape Parent) : Shape; // #class

public sealed record Unreachable(TypeModeling.Domain.Never Reason) : Shape;

public sealed record Custom(int[] Points) : Shape
{
    public bool Equals(Custom? other) => other is not null;

    public override int GetHashCode() => 0;
}

public sealed record Bag(List<int> Items); // #union-case

[Union]
public partial struct Holder
{
    partial void Case(Bag value);
    partial void Case(int value);
}
