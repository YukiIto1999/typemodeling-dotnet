// record は record でない class を基底型にできず、class は record を基底型にできないので、閉じた型と種類の違う入れ子の case は error にする
//@ requires CSharp9
//@ expect TYPMOD059 #record-in-class
//@ expect TYPMOD059 #class-in-record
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
//# form NestedPartialCase
[TypeModeling.Domain.Closed]
public abstract partial class Shape
{
    public partial record Circle(int Radius); // #record-in-class
}

[TypeModeling.Domain.Closed]
public abstract partial record Figure
{
    public partial class Dot { } // #class-in-record
}
