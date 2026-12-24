// Result の Succeeded を Failed より前に置く順序と同じ case どうしの値の順序での比較
// CompareTo と一致する比較の演算子
//@ prints True;True;True;-1;True
//# shared
using System;
using System.Linq;
using TypeModeling.Domain;

//# form ComparableResult
public static class Probe
{
    public static string Run()
    {
        Result<int, string> one = Result.Succeeded(1);
        Result<int, string> two = Result.Succeeded(2);
        Result<int, string> early = Result.Failed("a");
        Result<int, string> late = Result.Failed("b");
        var sorted = new[] { late, two, early, one }.OrderBy(result => result);
        return (one < two) + ";" + (two < early) + ";" + (late >= early) + ";" + Math.Sign(one.CompareTo(two)) + ";"
            + sorted.SequenceEqual(new[] { one, two, early, late });
    }
}
