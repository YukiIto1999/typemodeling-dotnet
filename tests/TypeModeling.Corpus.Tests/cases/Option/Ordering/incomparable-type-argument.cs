// 比較できない型引数の Option の順序を比べる式の build の時の停止
// 理由: 実行時の例外
// 比べ方を渡す式と比較できる型引数の式の通過
//@ expect TYPMOD050 #operator
//@ expect TYPMOD050 #nullable-operator
//@ expect TYPMOD050 #min
//@ expect TYPMOD050 #then-by
//@ expect TYPMOD050 #array-sort
//@ expect TYPMOD050 #sorted-dictionary
//@ expect TYPMOD050 #constraint
//# shared
using System;
using System.Collections.Generic;
using System.Linq;
using TypeModeling.Domain;

public sealed class Contact
{
}

//# form ComparableOption
public static class Probe
{
    private static T Earliest<T>(IEnumerable<T> items) where T : IComparable => items.First();

    public static void Compare(Option<Contact> left, Option<Contact> right, Option<Contact>? maybe, Option<Contact>[] options, Option<string> name, Option<string> other)
    {
        _ = left > right; // #operator
        _ = maybe <= right; // #nullable-operator
        _ = options.Min(); // #min
        _ = options.OrderBy(option => 1).ThenBy(option => option); // #then-by
        Array.Sort(options); // #array-sort
        _ = new SortedDictionary<Option<Contact>, int>(); // #sorted-dictionary
        _ = Earliest(options); // #constraint
        _ = new SortedDictionary<Option<Contact>, int>(Comparer<Option<Contact>>.Create((first, second) => 0));
        Array.Sort(options, (first, second) => 0);
        _ = name < other;
        _ = new[] { name, other }.Max();
    }
}
