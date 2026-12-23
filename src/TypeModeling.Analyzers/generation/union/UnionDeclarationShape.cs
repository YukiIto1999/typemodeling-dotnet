using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Analyzers.Generation.Union;

/// <summary>C# 15 の union 宣言に当たる、case 型を並べた [Union] の partial struct の形</summary>
/// <remarks>
/// <c>union Pet(Cat, Dog);</c> は <c>[Union] partial struct Pet</c> に <c>partial void Case(Cat value);</c> を並べた形(C# 7.3 から)に対応する。
/// partial コンストラクタ <c>public partial Pet(Cat value);</c> を並べた形(C# 14 だけ)は廃止を予告中で、同じく生成する
/// </remarks>
internal static class UnionDeclarationShape
{
    /// <summary>case 型を宣言する partial method の名前</summary>
    private const string CaseMethodName = "Case";

    /// <summary>実装を持たない partial コンストラクタの宣言</summary>
    /// <param name="type">union 型</param>
    /// <returns>case 型を宣言する partial コンストラクタ</returns>
    internal static ImmutableArray<IMethodSymbol> CaseConstructors(INamedTypeSymbol type) =>
        [.. type.InstanceConstructors.Where(IsCaseConstructor)];

    /// <summary>case 型を宣言する partial method の宣言</summary>
    /// <param name="type">union 型</param>
    /// <returns>実装を持たない partial void Case の宣言</returns>
    internal static ImmutableArray<IMethodSymbol> CaseMethods(INamedTypeSymbol type) =>
        [.. type.GetMembers(CaseMethodName).OfType<IMethodSymbol>().Where(IsCaseMethod)];

    /// <summary>union 宣言の形かの判定</summary>
    /// <param name="type">判定対象の union 型</param>
    /// <returns>case 型を宣言する partial method か partial コンストラクタを持つ場合に true</returns>
    internal static bool IsDeclaration(INamedTypeSymbol type) =>
        !CaseMethods(type).IsEmpty || type.InstanceConstructors.Any(IsCaseConstructor);

    /// <summary>値型の case を持つ union 宣言の形かの判定</summary>
    /// <param name="type">union 型</param>
    /// <returns>case 型のどれかが値型で具体化されうるなら true</returns>
    /// <remarks>
    /// 値型の case を持つ union: case 別の保持と HasValue、TryGetValue を生成、C# 15 でも custom union の形が最終形
    /// 参照型の case だけの union: C# 15 の union 宣言の lowering と同じ形
    /// </remarks>
    internal static bool HasValueTypeCase(INamedTypeSymbol type) =>
        CaseMethods(type).Concat(CaseConstructors(type)).Any(declaration => IsValueTypeCase(declaration.Parameters[0].Type));

    /// <summary>値型の case 型かの判定</summary>
    /// <param name="caseType">case 型</param>
    /// <returns>値型、Nullable、参照型の制約の無い型引数なら true</returns>
    internal static bool IsValueTypeCase(ITypeSymbol caseType) => !caseType.IsReferenceType;

    /// <summary>case 型を宣言する partial コンストラクタかの判定</summary>
    /// <param name="constructor">判定対象のコンストラクタ</param>
    /// <returns>引数を一つだけ持つ partial の宣言なら true</returns>
    internal static bool IsCaseConstructor(IMethodSymbol constructor) =>
        constructor is { Parameters.Length: 1, IsPartialDefinition: true };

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
