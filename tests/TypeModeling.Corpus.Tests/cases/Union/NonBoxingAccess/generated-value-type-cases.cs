// 値型の case を持つ生成 union の case 別の保持と HasValue と TryGetValue で読む限りの boxing の無さ
//@ prints 42,True,False,text,0,4200
//# shared
using System;
using System.Runtime.CompilerServices;

public static partial class Probe
{
    public static string Run()
    {
        var number = new Reading(42);
        var text = new Reading("text");
        int read;
        int none;
        var found = Read(number, out read);
        var total = 0;
        Measure(number, ref total);
        total = 0;
        var allocated = Measure(number, ref total);
        return read + "," + found + "," + Read(text, out none) + "," + text.Value + "," + allocated + "," + total;
    }

    private static long Measure(Reading reading, ref int total)
    {
        var allocated = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread") ?? throw new InvalidOperationException());
        var before = allocated();
        for (var round = 0; round < 100; round++)
        {
            int value;
            if (Read(reading, out value))
                total += value;
        }

        return allocated() - before;
    }
}
//# form TryGetValue
[Union]
public partial struct Reading
{
    partial void Case(int value);
    partial void Case(string value);
}

public static partial class Probe
{
    private static bool Read(Reading reading, out int value)
    {
        value = 0;
        return reading.HasValue && reading.TryGetValue(out value);
    }
}
//# form TryGetValue from CSharp15
[Union]
public partial struct Reading
{
    partial void Case(int value);
    partial void Case(string value);
}

public static partial class Probe
{
    private static bool Read(Reading reading, out int value)
    {
        value = reading is int number ? number : 0;
        return reading is int;
    }
}
