using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Analyzers.Generation.Union;

/// <summary>C# 15 の union 宣言に当たる case 型を並べた [Union] の partial struct の形</summary>
/// <remarks>
/// <c>union Pet(Cat, Dog);</c> に対応する <c>[Union] partial struct Pet</c> に <c>partial void Case(Cat value);</c> を並べた形(C# 7.3 から)
/// partial コンストラクタ <c>public partial Pet(Cat value);</c> を並べた形の 0.6.0 での撤去と生成の廃止
/// </remarks>
internal static class UnionDeclarationShape
{
    /// <summary>case 型を宣言する partial method の名前</summary>
    internal const string CaseMethodName = "Case";

    /// <summary>union の member を足す生成 source の file 名の末尾</summary>
    internal const string SourceSuffix = ".Union.g.cs";

    /// <summary>case 型を宣言する partial method の宣言</summary>
    /// <param name="type">union 型</param>
    /// <returns>実装を持たない partial void Case の宣言</returns>
    internal static ImmutableArray<IMethodSymbol> CaseMethods(INamedTypeSymbol type) =>
        [.. type.GetMembers(CaseMethodName).OfType<IMethodSymbol>().Where(IsCaseMethod)];

    /// <summary>union 宣言の形かの判定</summary>
    /// <param name="type">判定対象の union 型</param>
    /// <returns>case 型を宣言する partial method を持つ場合に true</returns>
    internal static bool IsDeclaration(INamedTypeSymbol type) => !CaseMethods(type).IsEmpty;

    /// <summary>値型の case を持つ union 宣言の形かの判定</summary>
    /// <param name="type">union 型</param>
    /// <returns>case 型のどれかが値型で具体化されうるなら true</returns>
    /// <remarks>
    /// 値型の case を持つ union: case 別の保持と HasValue・TryGetValue を生成・C# 15 でも custom union の形が最終形
    /// 参照型の case だけの union: C# 15 の union 宣言の lowering と同じ形
    /// </remarks>
    internal static bool HasValueTypeCase(INamedTypeSymbol type) =>
        CaseMethods(type).Any(method => IsValueTypeCase(method.Parameters[0].Type));

    /// <summary>値型の case 型かの判定</summary>
    /// <param name="caseType">case 型</param>
    /// <returns>値型・Nullable・参照型の制約の無い型引数なら true</returns>
    internal static bool IsValueTypeCase(ITypeSymbol caseType) => !caseType.IsReferenceType;

    /// <summary>nullable の注釈を書ける版かの判定</summary>
    /// <param name="tree">union 型を宣言する tree</param>
    /// <returns>言語版が C# 8 以上なら true</returns>
    internal static bool LanguageHasNullableAnnotations(SyntaxTree tree) =>
        tree.Options is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp8 };

    /// <summary>case 型を宣言する partial method かの判定</summary>
    /// <param name="method">判定対象の method</param>
    /// <returns>利用者が実装を書かない引数一つの partial void の宣言のときの true</returns>
    /// <remarks>generator は空の実装を足すので generator の出力を含む compilation では実装が生成 source にある宣言も case の宣言</remarks>
    private static bool IsCaseMethod(IMethodSymbol method) =>
        method
            is {
                IsStatic: false,
                ReturnsVoid: true,
                Parameters.Length: 1,
                IsPartialDefinition: true
            }
        && method.Parameters[0].RefKind is RefKind.None or RefKind.In
        && (
            method.PartialImplementationPart is null
            || IsGeneratedBody(method.PartialImplementationPart)
        );

    /// <summary>generator が足した空の実装かの判定</summary>
    /// <param name="implementation">partial method の実装</param>
    /// <returns>実装が union の生成 source にあるなら true</returns>
    private static bool IsGeneratedBody(IMethodSymbol implementation) =>
        implementation.Locations.Length == 1
        && implementation
            .Locations[0]
            .SourceTree?.FilePath.EndsWith(SourceSuffix, System.StringComparison.Ordinal) == true;
}
