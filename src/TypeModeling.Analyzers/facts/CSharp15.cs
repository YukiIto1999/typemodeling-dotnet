using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Analyzers.Facts;

/// <summary>C# 15 の union と closed を、実行中のコンパイラと tree の言語の版が持つかの判定</summary>
/// <remarks>
/// analyzer が参照する Roslyn は C# 15 の版の名前を持たないので、版の値 1500 で比べる。
/// preview の版の値は 1500 より大きいが、C# 15 を知らないコンパイラの preview は union も closed も持たない。
/// コンパイラが機能を持つかは、その構文の SyntaxKind の名前で判定する(Roslyn 5.6 から union、5.9 から closed を preview で持つ)
/// </remarks>
internal static class CSharp15
{
    /// <summary>C# 15 の言語の版の値</summary>
    private const int Version = 1500;

    /// <summary>実行中のコンパイラが union 宣言の構文を持つか</summary>
    private static readonly bool CompilerHasUnions = Enum.IsDefined(typeof(SyntaxKind), "UnionDeclaration");

    /// <summary>実行中のコンパイラが closed の修飾子を持つか</summary>
    private static readonly bool CompilerHasClosed = Enum.IsDefined(typeof(SyntaxKind), "ClosedKeyword");

    /// <summary>コンパイラが言語の版によらず union 型の作成の member と Value を検査するか</summary>
    /// <remarks>
    /// C# 15 を知る Roslyn(5.12 で観測)は、C# 7.3 の版でも UnionAttribute を持つ型に CS9385 と CS9386 を出す。
    /// 言語の版の enum が値 1500 を持つかで、そのコンパイラかを判定する
    /// </remarks>
    internal static bool CompilerChecksUnionTypes { get; } = Enum.IsDefined(typeof(LanguageVersion), (LanguageVersion)Version);

    /// <summary>tree の言語が C# 15 の union を持つかの判定</summary>
    /// <param name="tree">判定する tree</param>
    /// <returns>コンパイラが union を持ち、tree の言語の版が C# 15 以上なら true</returns>
    internal static bool HasUnions(SyntaxTree tree) => CompilerHasUnions && Reaches(tree);

    /// <summary>tree の言語が C# 15 の closed を持つかの判定</summary>
    /// <param name="tree">判定する tree</param>
    /// <returns>コンパイラが closed を持ち、tree の言語の版が C# 15 以上なら true</returns>
    internal static bool HasClosed(SyntaxTree tree) => CompilerHasClosed && Reaches(tree);

    private static bool Reaches(SyntaxTree tree) =>
        tree.Options is CSharpParseOptions options && (int)options.LanguageVersion >= Version;
}
