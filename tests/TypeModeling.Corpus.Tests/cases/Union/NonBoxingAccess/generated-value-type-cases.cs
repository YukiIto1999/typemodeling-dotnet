// 値型の case を持つ生成 union の case 別の保持と HasValue と TryGetValue で読む限りの boxing の無さ
// C# 15 の直接の型の pattern の HasValue と TryGetValue への lowering による boxing の無さ
// 移行の連鎖: 明示の呼び出しの保持と Value への照合の直接の照合への書き換え
//@ prints 42,True,False,text,-,0,4200
//# shared
using System;
using System.Runtime.CompilerServices;

[Union]
public partial struct Reading
{
    partial void Case(int value);
    partial void Case(string value);
}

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
        return read + "," + found + "," + Read(text, out none) + "," + Text(text) + "," + Text(number) + "," + allocated + "," + total;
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
//# shared language
using System;
using System.Runtime.CompilerServices;

[Union]
public readonly struct Reading : IUnion
{
    private readonly int _number;
    private readonly string? _text;
    private readonly byte _case;

    public Reading(int value)
    {
        _number = value;
        _text = null;
        _case = 1;
    }

    public Reading(string value)
    {
        _number = 0;
        _text = value;
        _case = 2;
    }

    public object? Value => _case == 1 ? (object)_number : _text;

    public bool HasValue => _case != 0;

    public bool TryGetValue(out int value)
    {
        value = _number;
        return _case == 1;
    }

    public bool TryGetValue(out string? value)
    {
        value = _text;
        return _case == 2;
    }
}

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
        return read + "," + found + "," + Read(text, out none) + "," + Text(text) + "," + Text(number) + "," + allocated + "," + total;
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
public static partial class Probe
{
    private static bool Read(Reading reading, out int value)
    {
        value = 0;
        return reading.HasValue && reading.TryGetValue(out value);
    }

    private static string Text(Reading reading) => reading.Value is string text ? text : "-";
}
//# form DirectMatch from CSharp15
public static partial class Probe
{
    private static bool Read(Reading reading, out int value)
    {
        value = reading is int number ? number : 0;
        return reading is int;
    }

    private static string Text(Reading reading) => reading is string text ? text : "-";
}
