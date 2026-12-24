using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>試験の arm に書く型と member の名前と switch の位置からの参照の可否</summary>
/// <param name="model">switch を含む tree の semantic model</param>
/// <param name="position">参照の可否を判定する switch の位置</param>
public sealed class TypeText(SemanticModel model, int position)
{
    /// <summary>型 pattern に書ける global:: から完全に修飾し nullable の注釈を除いた名前の書式</summary>
    /// <remarks>
    /// 最小の修飾の名前は switch の位置で同じ名前の property・field・parameter・局所変数があると
    /// 型 pattern の位置での型でなくその member への結び付きのための不使用
    /// </remarks>
    private static readonly SymbolDisplayFormat PatternTypeFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
                | SymbolDisplayMiscellaneousOptions.UseSpecialTypes
        );

    /// <summary>switch の位置で symbol が参照できるかの判定</summary>
    /// <param name="symbol">参照の可否を調べる symbol</param>
    /// <returns>switch の位置から参照できる場合に true</returns>
    internal bool IsAccessible(ISymbol symbol) => model.IsAccessible(position, symbol);

    /// <summary>switch の位置の言語が list pattern を持つか</summary>
    internal bool HasListPatterns =>
        model.SyntaxTree.Options
            is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp11 };

    /// <summary>型 pattern に書く型の名前</summary>
    /// <param name="type">名前にする型</param>
    /// <returns>global:: から修飾したどの位置でも型に結ばれる名前</returns>
    /// <remarks>名前で書けない型の名前での足した arm の compile のエラー
    /// その試験の switch 式を網羅とみなさない扱い</remarks>
    public static string Render(ITypeSymbol type)
    {
        if (
            type is INamedTypeSymbol
            {
                OriginalDefinition.SpecialType: SpecialType.System_Nullable_T
            } nullable
        )
            return Render(nullable.TypeArguments[0]);

        return type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            .ToDisplayString(PatternTypeFormat);
    }

    /// <summary>enum の member を指す定数 pattern</summary>
    /// <param name="member">enum の名前付きの member</param>
    /// <returns>global:: から修飾したどの位置でも member に結ばれる参照</returns>
    /// <remarks>keyword と同じ名前かを問わない @ の付与
    /// 理由: どの識別子にも付けられる @</remarks>
    internal static string RenderEnumMember(IFieldSymbol member) =>
        Render(member.ContainingType) + ".@" + member.Name;
}
