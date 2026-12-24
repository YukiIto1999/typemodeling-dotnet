// 定数でない値の閉じた enum への変換への TYPMOD019 の報告(閉じていない enum は制限の対象外)
// 理由: 値が member に当たるかを compile の時に決められない変換
//@ expect TYPMOD019 #variable
//# shared
public static class Conversions
{
    public static Color FromVariable(int value) => (Color)value; // #variable

    public static Open FromVariableToOpen(int value) => (Open)value;
}

public enum Open
{
    None,
}
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Color
{
    Red,
    Green,
    Blue,
}
