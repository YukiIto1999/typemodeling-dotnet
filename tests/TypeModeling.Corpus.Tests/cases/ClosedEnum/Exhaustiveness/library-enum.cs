// 別の assembly の閉じた enum も、その全ての member を扱う switch 式で網羅する
//@ requires CSharp8
//@ prints red,green
//# shared
public static class Probe
{
    public static string Run() => Describe(Light.Red) + "," + Describe(Light.Green);

    private static string Describe(Light light) =>
        light switch
        {
            Light.Red => "red",
            Light.Green => "green",
        };
}
//# form ClosedEnumAttribute
//# library
[TypeModeling.Domain.Closed]
public enum Light
{
    Red,
    Green,
}
