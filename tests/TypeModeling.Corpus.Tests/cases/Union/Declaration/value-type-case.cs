// 値型の case を持つ形の C# 15 でも生成の形のままの使用と union の宣言の同じ値の object 一つへの boxing の保持
//@ prints count:3,paw
//@ no-migration ValueTypeCase 値型の case を持つ型への TYPMOD301 の報告の対象外(値型の case を boxing せずに持つ生成の形)
//# shared
using System.Runtime.CompilerServices;

public readonly struct Paw { }

public static class Probe
{
    public static string Run() => Describe(new Pet(3)) + "," + Describe(new Pet(new Paw()));

    private static string Describe(Pet pet) => pet.Value is int count ? "count:" + count : "paw";
}
//# form CaseDeclaration
[Union]
public partial struct Pet
{
    partial void Case(int value);
    partial void Case(Paw value);
}
//# form UnionDeclaration
public union Pet(int, Paw);
