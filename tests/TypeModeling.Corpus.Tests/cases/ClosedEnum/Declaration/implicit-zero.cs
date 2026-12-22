// 閉じた enum の既定値は 0 に当たる member で、最初の member の暗黙の 0 も明示の 0 も同じに扱い、何も報告しない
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
