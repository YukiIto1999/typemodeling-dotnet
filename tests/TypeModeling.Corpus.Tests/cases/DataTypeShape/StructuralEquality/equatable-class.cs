// 参照の異なる等しい値、表示しない private の状態、表示にだけ現れる計算した値、sealed の補完
//@ prints True,True,True,True,True,Circle { Radius = 2, Diameter = 4 }
//@ no-migration ChangesMeaning 表示しない private の field は record の位置引数にならない
//# shared
public static class Probe
{
    public static string Run()
    {
        var a = new Circle(2, 3);
        var b = new Circle(2, 3);
        return (a == b) + "," + a.Equals((object)b) + "," + (a.GetHashCode() == b.GetHashCode()) + "," +
            (a != new Circle(2, 4)) + "," + typeof(Circle).IsSealed + "," + a;
    }
}
//# form EquatableClass
[TypeModeling.Domain.Equatable]
public partial class Circle
{
    public int Radius { get; }
    private readonly int _id;
    public int Diameter => 2 * Radius;
    public Circle(int radius, int id) { Radius = radius; _id = id; }
}
