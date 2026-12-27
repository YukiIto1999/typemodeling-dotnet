using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Generation.Derivation;
using TypeModeling.Analyzers.Generation.NestedCase;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.Analyzers.Generation.ValueObject;

namespace TypeModeling.Analyzers.Generation;

/// <summary>利用者の型に member や基底型を足す partial の宣言の source の部品</summary>
internal static class PartialDeclaration
{
    /// <summary>型ごとの生成 source の hint 名の末尾</summary>
    private static readonly string[] Suffixes =
    [
        DerivationGenerator.SourceSuffix,
        NestedCaseGenerator.SourceSuffix,
        UnionDeclarationShape.SourceSuffix,
        ValueObjectGenerator.SourceSuffix,
    ];

    /// <summary>TypeModeling の generator の出力かの判定</summary>
    /// <param name="tree">構文木</param>
    /// <returns>型ごとの生成 source の hint 名を持てば true</returns>
    /// <remarks>true の構文木の宣言: 利用者の型の種類の変更に合わせて種類の変わる宣言
    /// 他の generator や道具の出力の宣言: 種類の変わらない宣言</remarks>
    internal static bool IsOutput(SyntaxTree tree) =>
        Array.Exists(Suffixes, suffix => tree.FilePath.EndsWith(suffix, StringComparison.Ordinal));

    /// <summary>外側の型が全て partial かの判定</summary>
    /// <param name="type">入れ子の型</param>
    /// <returns>外側の型の全ての宣言が partial なら true</returns>
    internal static bool AllContainersArePartial(INamedTypeSymbol type) =>
        Containers(type)
            .All(container =>
                container
                    .DeclaringSyntaxReferences.Select(reference => reference.GetSyntax())
                    .OfType<TypeDeclarationSyntax>()
                    .All(syntax => syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
            );

    /// <summary>型を囲む namespace と外側の型の partial の宣言の書き出し</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="type">宣言する型</param>
    /// <returns>開いた波括弧の数
    /// <see cref="AppendClosing"/> への引数</returns>
    internal static int AppendOpening(StringBuilder builder, INamedTypeSymbol type)
    {
        var depth = 0;
        if (!type.ContainingNamespace.IsGlobalNamespace)
        {
            builder
                .AppendLine($"namespace {type.ContainingNamespace.ToDisplayString()}")
                .AppendLine("{");
            depth++;
        }

        foreach (var container in Containers(type))
        {
            builder.AppendLine($"partial {Keyword(container)} {Name(container)}").AppendLine("{");
            depth++;
        }

        return depth;
    }

    /// <summary>型を囲む宣言の閉じ</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="depth"><see cref="AppendOpening"/> が開いた波括弧の数</param>
    internal static void AppendClosing(StringBuilder builder, int depth)
    {
        for (var level = 0; level < depth; level++)
            builder.AppendLine("}");
    }

    /// <summary>型ごとの生成 source の hint 名</summary>
    /// <param name="type">生成する型</param>
    /// <param name="suffix">生成の種類を表す末尾
    /// 「.Union.g.cs」など</param>
    /// <returns>完全修飾の名前に末尾を付けた hint 名</returns>
    internal static string HintName(INamedTypeSymbol type, string suffix) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
            .Replace("global::", "")
            .Replace('<', '[')
            .Replace('>', ']') + suffix;

    /// <summary>partial 宣言の型の種類の keyword</summary>
    /// <param name="type">宣言する型</param>
    /// <returns>class・struct・record・record struct・union・interface のいずれか</returns>
    internal static string Keyword(INamedTypeSymbol type) =>
        (type.IsRecord, type.TypeKind) switch
        {
            (true, TypeKind.Struct) => "record struct",
            (true, _) => "record",
            (false, TypeKind.Struct) when Facts.UnionTypeSet.IsLanguageUnion(type) => "union",
            (false, TypeKind.Struct) => "struct",
            (false, TypeKind.Interface) => "interface",
            _ => "class",
        };

    /// <summary>型引数を含む型の宣言名</summary>
    /// <param name="type">宣言する型</param>
    /// <returns>型引数の並びを含む名前</returns>
    internal static string Name(INamedTypeSymbol type) =>
        type.TypeParameters.IsEmpty
            ? Escape(type.Name)
            : $"{Escape(type.Name)}<{string.Join(", ", type.TypeParameters.Select(parameter => Escape(parameter.Name)))}>";

    /// <summary>keyword と衝突する識別子の escape</summary>
    /// <param name="identifier">識別子</param>
    /// <returns>keyword なら @ を付けた識別子</returns>
    internal static string Escape(string identifier) =>
        SyntaxFacts.GetKeywordKind(identifier) == SyntaxKind.None ? identifier : "@" + identifier;

    /// <summary>外側から並べた入れ子の外側の型</summary>
    /// <param name="type">入れ子の型</param>
    /// <returns>外側の型</returns>
    private static List<INamedTypeSymbol> Containers(INamedTypeSymbol type)
    {
        var containers = new List<INamedTypeSymbol>();
        for (
            var container = type.ContainingType;
            container is not null;
            container = container.ContainingType
        )
            containers.Insert(0, container);

        return containers;
    }
}

/// <summary>生成する source</summary>
/// <param name="HintName">生成 source の hint 名</param>
/// <param name="Text">生成 source</param>
internal sealed record GeneratedSource(string HintName, string Text);
