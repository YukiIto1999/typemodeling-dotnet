// 同じ case は member の辞書式、異なる case は名前や値でなく宣言の順。union では生成された構築子の順に比べる。string は値オブジェクトと同じく序数で比べる
//@ prints True,True,True,True,True,True,True,True
//# shared
using System.Runtime.CompilerServices;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        Shape first = new Shape.Square(9);
        Shape second = new Shape.Circle();
        var a = new Pair(1, 9);
        var b = new Pair(2, 0);
        return (first < second) + "," + (first > new Shape.Square(8)) + "," + (a < b) + "," + (a == new Pair(1, 9)) + "," +
            (new Choice(b) < new Choice(0)) + "," + (new Choice(b) > new Choice(a)) + "," +
            (new Named("B") < new Named("a")) + "," + (new Choice("B") < new Choice("a"));
    }
}
//# form ComparableType
[Closed, Comparable]
public abstract partial class Shape
{
    [Equatable]
    public partial class Square
    {
        public int Side { get; }
        public Square(int side) { Side = side; }
    }

    [Equatable]
    public partial class Circle { }
}

[Comparable]
public readonly partial struct Pair
{
    public readonly int Z;
    public int A { get; }
    public Pair(int z, int a) { Z = z; A = a; }
}

[Comparable]
public readonly partial struct Named
{
    public string Name { get; }
    public Named(string name) { Name = name; }
}

[Union, Comparable]
public partial struct Choice
{
    partial void Case(Pair value);
    partial void Case(int value);
    partial void Case(string value);
}
