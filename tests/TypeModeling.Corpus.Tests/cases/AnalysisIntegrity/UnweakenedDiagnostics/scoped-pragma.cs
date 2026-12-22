// restore で範囲を閉じた #pragma warning disable も、範囲の中の TypeModeling の診断を消すので TYPMOD022 になる。診断を指定しない disable も同じ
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
