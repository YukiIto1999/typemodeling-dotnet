// get だけの property を連ねて更新しても、元の値と private の field は変えない。手書きの With は使い続ける
//@ prints 1,a,9;2,b,9;manual
//@ no-migration ChangesMeaning private の field と初期化子を持つ property は位置引数にならない
//# shared
public static class Probe
{
    public static string Run()
    {
        var original = new Point<string>(1, "a", 9);
        var changed = original.WithSize(2).WithName("b");
        return original + ";" + changed + ";" + changed.WithCode(0);
    }
}
//# form WithMethods
[TypeModeling.Domain.Equatable]
public partial class Point<T>
{
    private readonly int _id;
    public int Size { get; }
    public T Name { get; }
    public int Code { get; } = 7;
    public Point(int size, T name, int id) { Size = size; Name = name; _id = id; }
    public string WithCode(int value) => "manual";
    public override string ToString() => Size + "," + Name + "," + _id;
}
