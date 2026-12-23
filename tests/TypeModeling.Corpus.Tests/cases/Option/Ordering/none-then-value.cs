// Option は None を Some より前に置き、Some どうしは値の順序で比べ、比較の演算子は CompareTo と一致する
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
