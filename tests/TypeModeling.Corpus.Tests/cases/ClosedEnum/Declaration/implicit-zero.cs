// 閉じた enum の既定値の 0 に当たる member
// 最初の member の暗黙の 0 と明示の 0 の同じ扱いと報告の無さ
//@ prints Red,Off
//# shared
public static class Probe
{
    public static string Run() => default(Color) + "," + default(Power);
}
//# form ClosedEnumAttribute
[TypeModeling.Domain.Closed]
public enum Color
{
    Red,
    Green,
    Blue,
}

[TypeModeling.Domain.Closed]
public enum Power
{
    On = 1,
    Off = 0,
}
