// member に付けた SuppressMessage も TYPMOD022 になる形
// 理由: その member の中の TypeModeling の診断を消す働き
//@ expect TYPMOD022 #member
//# shared
using System.Diagnostics.CodeAnalysis;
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
    [SuppressMessage("TypeModeling", "TYPMOD017")] // #member
    public static void Run()
    {
        Till.Issue();
    }
}
