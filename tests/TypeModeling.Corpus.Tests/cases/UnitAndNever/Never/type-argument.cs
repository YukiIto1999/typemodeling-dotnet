// Never は型引数と引数の型に置く名前で、完了しない式は throw 式で書ける
//@ prints 42;none;stopped
//# shared
using System;
using TypeModeling.Domain;

//# form Never
public static class Probe
{
    public static string Run()
    {
        Result<int, Never> always = Result.Succeeded(42);
        Option<Never> nothing = Option.None;
        string stopped;
        try
        {
            Stop();
            stopped = "returned";
        }
        catch (InvalidOperationException)
        {
            stopped = "stopped";
        }

        return always.IntoValue() + ";" + (nothing.IsNone(out _) ? "none" : "some") + ";" + stopped;
    }

    private static Never Stop() => throw new InvalidOperationException();
}
