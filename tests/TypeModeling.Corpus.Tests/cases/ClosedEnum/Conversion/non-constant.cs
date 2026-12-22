// 定数でない値の閉じた enum への変換は、値が member に当たるかを compile の時に決められないので TYPMOD019 が報告する(閉じていない enum は制限しない)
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
