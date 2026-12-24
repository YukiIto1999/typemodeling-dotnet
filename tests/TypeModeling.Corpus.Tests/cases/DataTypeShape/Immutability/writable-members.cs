// 書き込める field と set を持つ property と indexer への閉じた class とその下の型と union の case 型での警告
// 理由: case の値を作った後に変える member
//@ expect TYPMOD030 #base-field
//@ expect TYPMOD030 #setter
//@ expect TYPMOD030 #private-setter
//@ expect TYPMOD030 #indexer
//@ expect TYPMOD030 #union-case-field
//# shared
using System.Runtime.CompilerServices;

//# form ReadOnlyMembers
[TypeModeling.Domain.Closed]
public abstract class Shape
{
    public int Version; // #base-field
}

public sealed class Circle : Shape
{
    private readonly int[] _points = new int[1];

    public static int Count;

    public int Radius { get; set; } // #setter

    public int Area { get; private set; } // #private-setter

    public int this[int index] { get { return _points[index]; } set { _points[index] = value; } } // #indexer
}

public sealed class Label { public string Text = ""; } // #union-case-field

[Union]
public partial struct Content
{
    partial void Case(Label value);
    partial void Case(int value);
}
