// union の型の一つ以上の作成の member
// C# 15 の CS9385 に当たる TYPMOD012
//@ expect CS9385 #shape
//# shared
using System.Runtime.CompilerServices;
//# form CustomUnion
[Union]
public readonly struct Shape : IUnion // #shape
{
    public object Value { get; }
}
