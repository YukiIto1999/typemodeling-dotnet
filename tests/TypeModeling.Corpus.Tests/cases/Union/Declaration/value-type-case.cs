// 値型の case を持つ形は C# 15 でも生成の形のまま使い、union の宣言は同じ値を object 一つに boxing して持つ
//@ prints count:3,paw
//@ no-migration ValueTypeCase 生成の形は値型の case を boxing せずに持つので、TYPMOD301 は値型の case を持つ型を報告しない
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
