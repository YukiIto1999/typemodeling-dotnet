// 比較できない型引数の Result を比べると実行時に例外になるので、順序を比べる式は build の時に止まり、比べ方を渡す式と比較できる型引数の式は通る
//@ expect TYPMOD050 #operator
//@ expect TYPMOD050 #compare-to
//@ expect TYPMOD050 #order-by
//@ expect TYPMOD050 #tuple-key
//@ expect TYPMOD050 #sort
//@ expect TYPMOD050 #sorted-set
//@ expect TYPMOD050 #default-comparer
//@ expect TYPMOD050 #constraint
//# shared
using System;
using System.Collections.Generic;
using System.Linq;
using TypeModeling.Domain;

public sealed class Reason
{
}

//# form ComparableResult
public static class Probe
{
    private static T Larger<T>(T left, T right) where T : IComparable<T> => left.CompareTo(right) < 0 ? right : left;

    public static void Compare(Result<int, Reason> left, Result<int, Reason> right, List<Result<int, Reason>> results, Result<int, Never> settled, Result<int, Never> other)
    {
        _ = left < right; // #operator
        _ = left.CompareTo(right); // #compare-to
        _ = results.OrderBy(result => result); // #order-by
        _ = results.OrderBy(result => (result, 1)); // #tuple-key
        results.Sort(); // #sort
        _ = new SortedSet<Result<int, Reason>>(results); // #sorted-set
        _ = Comparer<Result<int, Reason>>.Default; // #default-comparer
        _ = Larger(left, right); // #constraint
        results.Sort((first, second) => 0);
        _ = settled < other;
        _ = Larger(settled, other);
    }
}
