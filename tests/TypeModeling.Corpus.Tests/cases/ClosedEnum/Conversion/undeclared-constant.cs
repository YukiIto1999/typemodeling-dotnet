// 名前付きの member に当たらない定数の閉じた enum への変換は、TYPMOD019 が報告する
//@ expect TYPMOD019 #literal
//@ expect TYPMOD019 #const
//# shared
public static class Conversions
{
    private const int Missing = 3;

    public static Color FromLiteral() => (Color)10; // #literal

    public static Color FromConst() => (Color)Missing; // #const
}
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Color
{
    Red,
    Green,
    Blue,
}
