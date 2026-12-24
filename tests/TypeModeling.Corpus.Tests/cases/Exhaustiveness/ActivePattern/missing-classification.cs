// 扱わない分類を残すときの switch 文の TYPMOD025 と switch 式の CS8509 の残り
//@ expect CS8509 #switch
//@ prints even,threw
//# shared
using System;
using TypeModeling.Domain;

[Closed]
public enum Parity
{
    Even,
    Odd,
}

public static partial class Probe
{
    public static string Run() => Describe(4) + "," + Throwing(7);

    private static Parity Classify(int number) => number % 2 == 0 ? Parity.Even : Parity.Odd;

    private static string Throwing(int number)
    {
        try
        {
            return Describe(number);
        }
        catch (InvalidOperationException)
        {
            return "threw";
        }
    }
}
//# form ClassifierFunction
public static partial class Probe
{
    private static string Describe(int number)
    {
        switch (Classify(number)) // #switch
        {
            case Parity.Even:
                return "even";
            default:
                throw new InvalidOperationException();
        }
    }
}
//# form ClassifierFunction from CSharp8
public static partial class Probe
{
    private static string Describe(int number) =>
        Classify(number) switch // #switch
        {
            Parity.Even => "even",
        };
}
