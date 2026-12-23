// 閉じた enum へは、名前付きの member に当たる定数、同じ値の const、0 を変換でき、何も報告しない
//@ prints Red,Green,Blue,Blue
//# shared
public static class Probe
{
    private const int BlueValue = 2;

    public static string Run() => Zero() + "," + FromLiteral() + "," + FromConst() + "," + Same(Color.Blue);

    private static Color Zero() => 0;

    private static Color FromLiteral() => (Color)1;

    private static Color FromConst() => (Color)BlueValue;

    private static Color Same(Color color) => (Color)color;
}
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Color
{
    Red,
    Green,
    Blue,
}
