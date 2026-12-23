// 定数でない operand の閉じた enum を返す演算は、結果が member に当たるかを決められないので TYPMOD020 が報告する
//@ expect TYPMOD020 #add
//@ expect TYPMOD020 #increment
//@ expect TYPMOD020 #compound
//# shared
public static class Operations
{
    public static Color Next(Color color) => color + 1; // #add

    public static Color Increment(Color color) => ++color; // #increment

    public static Color Shift(Color color)
    {
        color += 1; // #compound
        return color;
    }
}
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Color
{
    Red,
    Green,
    Blue,
}
