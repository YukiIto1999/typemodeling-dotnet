// 定数どうしでも名前付きの member に当たらない結果を作る演算は、TYPMOD020 が報告する
//@ expect TYPMOD020 #or
//@ expect TYPMOD020 #add
//# shared
public static class Operations
{
    public static Color Combined() => Color.Green | Color.Blue; // #or

    public static Color AfterLast() => Color.Blue + 1; // #add
}
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Color
{
    Red,
    Green,
    Blue,
}
