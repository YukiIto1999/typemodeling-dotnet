// generator が sealed と閉じた型への基底を補えない partial の宣言は case にならず、網羅から黙って漏れるので error にする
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
