using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Analyzers.Generation.Union;

/// <summary>C# 15 の union 宣言に当たる、case 型を並べた [Union] の partial struct の形</summary>
/// <remarks>
/// <c>union Pet(Cat, Dog);</c> は <c>[Union] partial struct Pet</c> に <c>partial void Case(Cat value);</c> を並べた形(C# 7.3 から)に対応する。
/// partial コンストラクタ <c>public partial Pet(Cat value);</c> を並べた形は 0.6.0 で撤去し、生成しない
/// </remarks>
internal static class UnionDeclarationShape
{
    /// <summary>case 型を宣言する partial method の名前</summary>
    private const string CaseMethodName = "Case";

    /// <summary>case 型を宣言する partial method の宣言</summary>
    /// <param name="type">union 型</param>
    /// <returns>実装を持たない partial void Case の宣言</returns>
    internal static ImmutableArray<IMethodSymbol> CaseMethods(INamedTypeSymbol type) =>
        [.. type.GetMembers(CaseMethodName).OfType<IMethodSymbol>().Where(IsCaseMethod)];

    /// <summary>union 宣言の形かの判定</summary>
    /// <param name="type">判定対象の union 型</param>
    /// <returns>case 型を宣言する partial method を持つ場合に true</returns>
    internal static bool IsDeclaration(INamedTypeSymbol type) => !CaseMethods(type).IsEmpty;

    /// <summary>値型の case を持つかの判定</summary>
    /// <param name="type">union 型</param>
    /// <returns>case 型のどれかが参照型と定まらない(値型、Nullable、class 制約の無い型引数)場合に true</returns>
    /// <remarks>生成の形は値型の case を boxing せずに持つが、C# 15 の union 宣言は object 一つに boxing する</remarks>
    internal static bool HasValueTypeCase(INamedTypeSymbol type) =>
        CaseMethods(type).Any(method => !method.Parameters[0].Type.IsReferenceType);

    /// <summary>nullable の注釈を書ける版かの判定</summary>
    /// <param name="tree">union 型を宣言する tree</param>
    /// <returns>言語版が C# 8 以上なら true</returns>
    internal static bool LanguageHasNullableAnnotations(SyntaxTree tree) =>
        tree.Options is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp8 };

    /// <summary>case 型を宣言する partial method かの判定</summary>
    /// <param name="method">判定対象の method</param>
    /// <returns>実装を持たない、引数一つの partial void の宣言なら true</returns>
    private static bool IsCaseMethod(IMethodSymbol method) =>
        method is { IsStatic: false, ReturnsVoid: true, Parameters.Length: 1, IsPartialDefinition: true, PartialImplementationPart: null } &&
        method.Parameters[0].RefKind is RefKind.None or RefKind.In;
}
