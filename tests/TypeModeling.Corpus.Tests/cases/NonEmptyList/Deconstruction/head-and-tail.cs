// 空でない列の先頭と残りへの分解と両方の束縛
//@ prints 1;2,3
//# shared
using System.Linq;
using TypeModeling.Domain;

public static partial class Probe
{
    public static string Run() => Describe(NonEmptyList.Create(1, 2, 3));
}
//# form Deconstruct
public static partial class Probe
{
    private static string Describe(NonEmptyList<int> list)
    {
        var (head, tail) = list;
        return head + ";" + string.Join(",", tail.Select(item => item.ToString()));
    }
}
