// 順序を持たない member と case、根から読めない member、宣言の順が決まらない case、sealed でない具象の case、基底の状態を報告する
//@ expect TYPMOD055 #member
//@ expect TYPMOD057 #member
//@ expect TYPMOD055 #union
//@ expect TYPMOD055 #open
//@ expect TYPMOD055 #base
//@ expect TYPMOD055 #private
//@ expect TYPMOD055 #abstract
//@ expect TYPMOD055 #outside
//@ expect TYPMOD055 #unsealed
//# shared
using System.Runtime.CompilerServices;
using TypeModeling.Domain;

public class Item { public int Count { get; } }
//# form ComparableType
[Comparable]
public sealed partial class Holder
{
    public Item Value { get; } = new Item(); // #member
}

[Union, Comparable]
public partial struct Choice // #union
{
    partial void Case(Item value);
    partial void Case(int value);
}

[Comparable]
public abstract partial class Open { } // #open

[Comparable]
public sealed partial class Derived : Item { } // #base

[Closed, Comparable]
public abstract partial class Root
{
    public sealed class Hidden : Root
    {
        private int Secret { get; } // #private
    }

    public abstract class Branch : Root { } // #abstract

    public class Loose : Root { } // #unsealed
}

public sealed class External : Root { } // #outside
