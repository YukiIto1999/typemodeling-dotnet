// union の型の object の Value
// C# 15 の CS9386 に当たる TYPMOD013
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
