// union の型は object の Value を持つ。TYPMOD013 は C# 15 の CS9386 に当たる
//@ expect CS9386 #shape
//# shared
using System.Runtime.CompilerServices;

public sealed class Circle { }
//# form CustomUnion
[Union]
public readonly struct Shape // #shape
{
    public Shape(Circle value) { }
}
