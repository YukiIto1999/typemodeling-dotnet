using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;
using TypeModeling.Analyzers.Generation;
using TypeModeling.Analyzers.Generation.Union;

namespace TypeModeling.Analyzers.Diagnostics.UnionType;

/// <summary>union 宣言の形が C# 15 の union 宣言へ書き換えられるための制約</summary>
internal static class UnionDeclarationRules
{
    /// <summary>union 宣言の形の制約の検査</summary>
    /// <param name="context">symbol 解析 context</param>
    /// <param name="type">union 宣言の形の型</param>
    /// <param name="location">報告する位置</param>
    internal static void Check(
        SymbolAnalysisContext context,
        INamedTypeSymbol type,
        Location? location
    )
    {
        foreach (var (rule, at) in Violations(type, location, context.CancellationToken))
            context.ReportDiagnostic(Diagnostic.Create(rule, at, type.Name));
    }

    /// <summary>union 宣言の形の制約に反する箇所</summary>
    /// <param name="type">union 宣言の形の型</param>
    /// <param name="location">型の全体に掛かる違反の位置</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>違反の規則と位置の列</returns>
    /// <remarks>
    /// backing field を持つ自動実装 property と field キーワードの property の instance field としての数え方
    /// generator が足した Value の backing field と Case の形のコンストラクタの生成 source の位置での違反としての数え方
    /// 生成 code を解析しない設定による生成 source の位置の報告からの除外
    /// </remarks>
    internal static IEnumerable<(DiagnosticDescriptor Rule, Location? Location)> Violations(
        INamedTypeSymbol type,
        Location? location,
        CancellationToken cancellationToken
    )
    {
        if (type.TypeKind != TypeKind.Struct)
            yield return (UnionTypeRules.NotStruct, location);

        if (!PartialDeclaration.AllContainersArePartial(type))
            yield return (UnionTypeRules.NonPartialContainer, location);

        if (UnionTypeSet.MemberProvider(type) is not null)
            yield return (UnionTypeRules.MemberProvider, location);

        foreach (var member in type.GetMembers())
        {
            if (MemberViolation(member, cancellationToken) is { } rule)
                yield return (rule, member.Locations.FirstOrDefault());
        }
    }

    /// <summary>member が反する制約</summary>
    /// <param name="member">検査する member</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>反する規則
    /// 反しないなら null</returns>
    private static DiagnosticDescriptor? MemberViolation(
        ISymbol member,
        CancellationToken cancellationToken
    ) =>
        member switch
        {
            IFieldSymbol { IsStatic: false } => UnionTypeRules.InstanceField,
            IEventSymbol { IsStatic: false } @event
                when (@event.PartialImplementationPart ?? @event).AddMethod
                    is { IsImplicitlyDeclared: true } => UnionTypeRules.InstanceField,
            IMethodSymbol
            {
                MethodKind: MethodKind.Constructor,
                IsImplicitlyDeclared: false
            } constructor => ConstructorViolation(constructor, cancellationToken),
            _ => null,
        };

    /// <summary>partial でないコンストラクタが反する制約</summary>
    /// <param name="constructor">検査するコンストラクタ</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>反する規則
    /// 反しないなら null</returns>
    private static DiagnosticDescriptor? ConstructorViolation(
        IMethodSymbol constructor,
        CancellationToken cancellationToken
    )
    {
        if (constructor is { DeclaredAccessibility: Accessibility.Public, Parameters.Length: 1 })
            return UnionTypeRules.SingleParameterConstructor;

        var implementation = constructor.PartialImplementationPart ?? constructor;
        var callsThis =
            implementation.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken)
            is ConstructorDeclarationSyntax
            {
                Initializer.ThisOrBaseKeyword.RawKind: (int)SyntaxKind.ThisKeyword,
            };
        return callsThis ? null : UnionTypeRules.ConstructorWithoutThis;
    }
}
