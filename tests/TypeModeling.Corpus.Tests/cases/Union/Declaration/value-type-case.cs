// 値型の case を持つ形の union 宣言への TYPMOD308 の書き換え
// box せずに case の値を読む生成の HasValue と TryGetValue の利用の照合への書き換え
//@ prints count:3,paw,none
//# shared
using System.Runtime.CompilerServices;

public readonly struct Paw { }
//# form CaseDeclaration
[Union]
public partial struct Pet
{
    partial void Case(int value);
    partial void Case(Paw value);
}

public static class Probe
{
    public static string Run() =>
        Describe(new Pet(3)) + "," + Describe(new Pet(new Paw())) + "," + Describe((new Pet[1])[0]);

    private static string Describe(Pet pet)
    {
        if (!pet.HasValue)
            return "none";
        if (!pet.TryGetValue(out int count))
            return pet.TryGetValue(out Paw _) ? "paw" : "other";
        return "count:" + count;
    }
}
//# form UnionDeclaration
public union Pet(int, Paw);

public static class Probe
{
    public static string Run() =>
        Describe(new Pet(3)) + "," + Describe(new Pet(new Paw())) + "," + Describe((new Pet[1])[0]);

    private static string Describe(Pet pet)
    {
        if (pet is null)
            return "none";
        if (pet is not int count)
            return (pet is Paw) ? "paw" : "other";
        return "count:" + count;
    }
}
