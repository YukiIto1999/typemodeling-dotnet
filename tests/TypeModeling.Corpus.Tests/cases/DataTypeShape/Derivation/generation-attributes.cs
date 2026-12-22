// 二つの導出を別々の宣言に求めても、補う等価は一つで、生成した member だけに生成物の印がある
//@ prints True,True,True,False
//# shared
using System;
using System.CodeDom.Compiler;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        var point = new Point();
        IEquatable<Point> equality = point;
        IComparable<Point> order = point;
        return equality.Equals(new Point()) + "," + (order.CompareTo(point.WithX(1)) < 0) + "," + Generated("WithX") + "," + Generated("ToString");
    }

    private static bool Generated(string name) => Attribute.IsDefined(typeof(Point).GetMethod(name) ?? throw new MissingMethodException(), typeof(GeneratedCodeAttribute));
}
//# form GenerationAttributes
[Equatable]
public partial class Point
{
    public int X { get; }
    public override string ToString() => "point";
}

[Comparable]
public partial class Point { }
