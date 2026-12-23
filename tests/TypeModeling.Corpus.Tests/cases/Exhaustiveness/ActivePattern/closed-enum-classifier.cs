// 分類の関数が返す閉じた enum を照合し、全ての分類を扱えば網羅で何も報告しない
//@ prints even,odd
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
    public static string Run() => Describe(4) + "," + Describe(7);

    private static Parity Classify(int number) => number % 2 == 0 ? Parity.Even : Parity.Odd;
}
//# form ClassifierFunction
public static partial class Probe
{
    private static string Describe(int number)
    {
        switch (Classify(number))
        {
            case Parity.Even:
                return "even";
            case Parity.Odd:
                return "odd";
            default:
                throw new InvalidOperationException();
        }
    }
}
//# form ClassifierFunction from CSharp8
public static partial class Probe
{
    private static string Describe(int number) =>
        Classify(number) switch
        {
            Parity.Even => "even",
            Parity.Odd => "odd",
        };
}
