// C# 15 の union 宣言でも case の並びを使う
//@ requires CSharp15
//@ prints True,True
//# shared
public static class Probe
{
    public static string Run() => (new Choice(9L) < new Choice(0)) + "," + (new Choice(2) >= new Choice(1));
}
//# form ComparableType
[TypeModeling.Domain.Comparable]
public partial union Choice(long, int);
