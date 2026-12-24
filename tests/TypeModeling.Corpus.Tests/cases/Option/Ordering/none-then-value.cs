// Option の None を Some より前に置く順序と Some どうしの値の順序での比較
// CompareTo と一致する比較の演算子
//@ prints True;True;True;1;True
//# shared
using System;
using System.Linq;
using TypeModeling.Domain;

//# form ComparableOption
public static class Probe
{
    public static string Run()
    {
        Option<int> none = Option.None;
        Option<int> one = Option.Some(1);
        Option<int> two = Option.Some(2);
        var sorted = new[] { two, none, one }.OrderBy(option => option);
        return (none < one) + ";" + (one <= two) + ";" + (two > none) + ";" + Math.Sign(two.CompareTo(one)) + ";"
            + sorted.SequenceEqual(new[] { none, one, two });
    }
}
