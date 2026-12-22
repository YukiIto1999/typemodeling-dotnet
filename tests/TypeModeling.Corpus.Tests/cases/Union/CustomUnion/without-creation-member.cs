// union の型は作成の member を一つ以上持つ。TYPMOD012 は C# 15 の CS9385 に当たる
//@ expect CS9385 #shape
//# shared
using System.Runtime.CompilerServices;
//# form CustomUnion
[Union]
public readonly struct Shape : IUnion // #shape
{
    public object Value { get; }
}
