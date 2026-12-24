using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Analyzers.Facts;

/// <summary>C# 15 の union と closed を実行中のコンパイラと tree の言語の版が持つかの判定</summary>
/// <remarks>
/// 版の値 1500 での比較
/// 理由: analyzer が参照する Roslyn での C# 15 の版の名前の欠如
/// preview の版の値は 1500 より大きい値
/// C# 15 を知らないコンパイラの preview での union と closed の欠如
/// コンパイラが機能を持つかのその構文の SyntaxKind の名前での判定(Roslyn 5.6 からの union と 5.9 からの closed の preview での保持)
/// </remarks>
public static class CSharp15
{
    /// <summary>C# 15 の言語の版の値</summary>
    private const int Version = 1500;

    /// <summary>実行中のコンパイラが union 宣言の構文を持つか</summary>
    private static readonly bool CompilerHasUnions = Enum.IsDefined(
        typeof(SyntaxKind),
        "UnionDeclaration"
    );

    /// <summary>実行中のコンパイラが closed の修飾子を持つか</summary>
    private static readonly bool CompilerHasClosed = Enum.IsDefined(
        typeof(SyntaxKind),
        "ClosedKeyword"
    );

    /// <summary>コンパイラが言語の版によらず union 型の作成の member と Value を検査するか</summary>
    /// <remarks>
    /// C# 15 を知る Roslyn(5.12 で観測)の C# 7.3 の版でも UnionAttribute を持つ型への CS9385 と CS9386
    /// 言語の版の enum が値 1500 を持つかでのそのコンパイラかの判定
    /// </remarks>
    internal static bool CompilerChecksUnionTypes { get; } =
        Enum.IsDefined(typeof(LanguageVersion), (LanguageVersion)Version);

    /// <summary>tree の言語が C# 15 の union を持つかの判定</summary>
    /// <param name="tree">判定する tree</param>
    /// <returns>コンパイラが union を持ち tree の言語の版が C# 15 以上なら true</returns>
    public static bool HasUnions(SyntaxTree tree) => CompilerHasUnions && Reaches(tree);

    /// <summary>tree の言語が C# 15 の closed を持つかの判定</summary>
    /// <param name="tree">判定する tree</param>
    /// <returns>コンパイラが closed を持ち tree の言語の版が C# 15 以上なら true</returns>
    internal static bool HasClosed(SyntaxTree tree) => CompilerHasClosed && Reaches(tree);

    private static bool Reaches(SyntaxTree tree) =>
        tree.Options is CSharpParseOptions options && (int)options.LanguageVersion >= Version;
}
