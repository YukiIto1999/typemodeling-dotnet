// 閉じた enum の member を残す、default 節が throw だけの switch 文も TYPMOD025 が報告する
//@ expect CS8509 #switch
//@ prints red,threw
//# shared
using System;
using TypeModeling.Domain;

[Closed]
public enum Light
{
    Red,
    Green,
}

public static partial class Probe
{
    public static string Run() => Describe(Light.Red) + "," + Throwing(Light.Green);

    private static string Throwing(Light light)
    {
        try
        {
            return Describe(light);
        }
        catch (InvalidOperationException)
        {
            return "threw";
        }
    }
}
//# form ThrowingDefaultSwitchStatement
public static partial class Probe
{
    private static string Describe(Light light)
    {
        switch (light) // #switch
        {
            case Light.Red:
                return "red";
            default:
                throw new InvalidOperationException();
        }
    }
}
