// 比較できない型引数の Result の順序を比べる式の build の時の停止
// 理由: 実行時の例外
// 比べ方を渡す式と比較できる型引数の式の通過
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
