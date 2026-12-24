// 定数どうしで名前付きの member に当たる結果を作る演算と閉じた enum を返さない比較の報告の無さ
//@ prints Green,Green,True,True
//# shared
public static class Probe
{
    public static string Run() => Next() + "," + Previous() + "," + IsBlue(Color.Blue) + "," + AfterRed(Color.Green);

    private static Color Next() => Color.Red + 1;

    private static Color Previous() => Color.Blue - 1;

    private static bool IsBlue(Color color) => color == Color.Blue;

    private static bool AfterRed(Color color) => color > Color.Red;
}
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Color
{
    Red,
    Green,
    Blue,
}
