// 閉じた印は metadata に残り、別の assembly の閉じた enum への member に当たらない変換も TYPMOD019 が報告する
//@ expect TYPMOD019 #outside
//# shared
public static class Conversions
{
    public static Color Member() => (Color)1;

    public static Color Outside() => (Color)10; // #outside
}
//# form ClosedEnumAttribute
//# library
[TypeModeling.Domain.Closed]
public enum Color
{
    Red,
    Green,
    Blue,
}
