// restore で範囲を閉じた #pragma warning disable も TYPMOD022 になる形
// 理由: 範囲の中の TypeModeling の診断を消す働き
// 診断を指定しない disable も同じ扱い
//@ expect TYPMOD022 #named
//@ expect TYPMOD022 #bare
//# shared
using TypeModeling.Domain;

[MustUse]
public sealed class Receipt { }

public static class Till
{
    public static Receipt Issue() => new Receipt();
}
//# form GuardedDiagnostics
public static class Use
{
    public static void Run()
    {
#pragma warning disable TYPMOD017 // #named
        Till.Issue();
#pragma warning restore TYPMOD017
#pragma warning disable // #bare
        Till.Issue();
#pragma warning restore
    }
}
