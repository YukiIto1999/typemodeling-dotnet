// generator が sealed と閉じた型への基底を補えない partial の宣言の case にならない error
// 理由: 網羅から黙って漏れる宣言
//@ expect TYPMOD059 #struct
//@ expect TYPMOD059 #other-base
//@ expect TYPMOD059 #abstract
//@ expect TYPMOD059 #container
//# shared
public class Labeled { }
//# form NestedPartialCase
[TypeModeling.Domain.Closed]
public abstract partial class Shape
{
    public sealed class Point : Shape { }

    public partial class Circle { }

    public partial struct Origin { } // #struct

    public partial class Tagged : Labeled { } // #other-base

    public abstract partial class Polygon { } // #abstract

    public static partial class Names { }

    public partial interface IArea { }
}

[TypeModeling.Domain.Closed]
public abstract class Figure
{
    public partial class Dot { } // #container
}
