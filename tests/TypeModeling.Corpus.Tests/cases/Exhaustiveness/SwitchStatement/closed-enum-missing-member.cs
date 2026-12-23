// default 節の無い閉じた enum の値の switch 文が member を残すときの TYPMOD033 の報告
//@ no-migration NonUnionValueSubject 閉じた enum の値の switch 文は Value を通さず前の形と後の形が同じ
//@ expect TYPMOD033 #switch
//# shared
using TypeModeling.Domain;

[Closed]
public enum Light
{
    Red,
    Green,
}

public static partial class Probe
{
    public static string Run() => Describe(Light.Red);
}
//# form ExhaustiveSwitchStatement
public static partial class Probe
{
    private static string Describe(Light light)
    {
        var text = "";
        switch (light) // #switch
        {
            case Light.Red:
                text = "red";
                break;
        }

        return text;
    }
}
