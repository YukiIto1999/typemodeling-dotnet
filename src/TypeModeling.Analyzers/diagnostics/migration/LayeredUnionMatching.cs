using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>外側の case を束縛しその member の union の Value を照合する層</summary>
/// <param name="Outer">層の arm か switch 文の節</param>
/// <param name="Pattern">外側の case を束縛する宣言の pattern</param>
/// <param name="Variable">外側の case を束縛した変数</param>
/// <param name="Member">内側の union を持つ property</param>
/// <param name="Inner">内側の switch 式か switch 文</param>
/// <param name="Union">内側の union</param>
public sealed record LayeredUnionMatch(
    SyntaxNode Outer,
    DeclarationPatternSyntax Pattern,
    ILocalSymbol Variable,
    IPropertySymbol Member,
    SyntaxNode Inner,
    INamedTypeSymbol Union
);

/// <summary>一つの入れ子の pattern に書き換えられる層になった Value への照合の判定</summary>
/// <remarks>
/// switch 式での層: when の無い <c>T d => d.M.Value switch { … }</c> の arm
/// switch 文での層: 節が [<c>case T d:</c> の一つのラベル・内側の switch・break] のもの
/// 層としないもの: 内側の switch 文が goto case か goto default を含むもの
/// 層としないもの: ラベルを複数持つ節が d を使うもの
/// 層としないもの: 内側の switch 文が default も when の無い破棄の case も持たず外側の後の節が T の値に合いうるもの
/// 理由: 内側のどの節にも合わない値の外側の switch からの脱出と一つの入れ子の pattern での外側の後の節への進行の違い
/// </remarks>
public static class LayeredUnionMatching
{
    /// <summary>switch 式か switch 文の層になった arm と節</summary>
    /// <param name="node">外側の switch 式か switch 文</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>層
    /// 無ければ空</returns>
    public static ImmutableArray<LayeredUnionMatch> Of(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        node switch
        {
            SwitchExpressionSyntax switchExpression =>
            [
                .. switchExpression
                    .Arms.Select(arm => Arm(arm, model, cancellationToken))
                    .OfType<LayeredUnionMatch>(),
            ],
            SwitchStatementSyntax switchStatement =>
            [
                .. switchStatement
                    .Sections.Select(section => Section(section, model, cancellationToken))
                    .OfType<LayeredUnionMatch>(),
            ],
            _ => [],
        };

    /// <summary>構文が外側の case の変数を使うかの判定</summary>
    /// <param name="scope">調べる構文
    /// 無ければ未使用</param>
    /// <param name="variable">外側の case を束縛した変数</param>
    /// <param name="model">構文の semantic model</param>
    /// <returns>変数を参照すれば true</returns>
    public static bool Uses(SyntaxNode? scope, ILocalSymbol variable, SemanticModel model) =>
        scope is not null
        && scope
            .DescendantNodesAndSelf()
            .OfType<IdentifierNameSyntax>()
            .Any(name =>
                name.Identifier.ValueText == variable.Name
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name).Symbol, variable)
            );

    /// <summary>switch 式の層の arm</summary>
    /// <param name="arm">外側の arm</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>層なら層
    /// それ以外は null</returns>
    private static LayeredUnionMatch? Arm(
        SwitchExpressionArmSyntax arm,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        arm
            is {
                WhenClause: null,
                Pattern: DeclarationPatternSyntax
                {
                    Designation: SingleVariableDesignationSyntax
                } pattern,
                Expression: SwitchExpressionSyntax { Arms.Count: > 0 } inner
            }
            ? Layer(arm, pattern, inner, inner.GoverningExpression, model, cancellationToken)
            : null;

    /// <summary>switch 文の層の節</summary>
    /// <param name="section">外側の節</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>層なら層
    /// それ以外は null</returns>
    private static LayeredUnionMatch? Section(
        SwitchSectionSyntax section,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            section.Labels.Count != 1
            || section.Labels[0]
                is not CasePatternSwitchLabelSyntax
                {
                    WhenClause: null,
                    Pattern: DeclarationPatternSyntax
                    {
                        Designation: SingleVariableDesignationSyntax
                    } pattern
                }
            || section.Statements.Count != 2
            || section.Statements[0] is not SwitchStatementSyntax { Sections.Count: > 0 } inner
            || section.Statements[1] is not BreakStatementSyntax
            || UnionValueMatching.HasGoto(inner)
            || (
                !inner.Sections.SelectMany(innerSection => innerSection.Labels).Any(CatchesAll)
                && LaterSectionMayMatch(section, pattern, model, cancellationToken)
            )
            || Layer(section, pattern, inner, inner.Expression, model, cancellationToken)
                is not { } layer
        )
            return null;

        return inner.Sections.Any(innerSection =>
            innerSection.Labels.Count > 1 && Uses(innerSection, layer.Variable, model)
        )
            ? null
            : layer;
    }

    /// <summary>switch 文のラベルが全ての値に合うかの判定</summary>
    /// <param name="label">内側の switch 文のラベル</param>
    /// <returns>default か when の無い破棄の case なら true</returns>
    private static bool CatchesAll(SwitchLabelSyntax label) =>
        label
            is DefaultSwitchLabelSyntax
                or CasePatternSwitchLabelSyntax
                {
                    WhenClause: null,
                    Pattern: DiscardPatternSyntax
                        or VarPatternSyntax { Designation: DiscardDesignationSyntax }
                };

    /// <summary>外側の後の節が層の外側の case の値に合いうるかの判定</summary>
    /// <param name="section">層の節</param>
    /// <param name="pattern">外側の case を束縛する宣言の pattern</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>後の節に default・pattern でないラベル・絞る型へ case の型から変換できる pattern のどれかがあれば true</returns>
    private static bool LaterSectionMayMatch(
        SwitchSectionSyntax section,
        DeclarationPatternSyntax pattern,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            model.GetTypeInfo(pattern.Type, cancellationToken).Type is not { } matched
            || section.Parent is not SwitchStatementSyntax outer
        )
            return true;

        return outer
            .Sections.SkipWhile(other => other != section)
            .Skip(1)
            .SelectMany(other => other.Labels)
            .Any(label =>
                label is not CasePatternSwitchLabelSyntax later
                || model.GetOperation(later.Pattern, cancellationToken)
                    is not IPatternOperation operation
                || model
                    .Compilation.ClassifyCommonConversion(matched, operation.NarrowedType)
                    .Exists
            );
    }

    /// <summary>内側の照合の対象が外側の case の変数の member の union の Value である層</summary>
    /// <param name="outer">外側の arm か節</param>
    /// <param name="pattern">外側の case を束縛する宣言の pattern</param>
    /// <param name="inner">内側の switch 式か switch 文</param>
    /// <param name="governing">内側の照合の対象</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>対象が <c>d.M.Value</c> なら層
    /// それ以外は null</returns>
    private static LayeredUnionMatch? Layer(
        SyntaxNode outer,
        DeclarationPatternSyntax pattern,
        SyntaxNode inner,
        ExpressionSyntax governing,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        governing
            is MemberAccessExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax
                {
                    RawKind: (int)SyntaxKind.SimpleMemberAccessExpression,
                    Expression: IdentifierNameSyntax variable
                } holder,
            }
        && UnionValueMatching.UnionOfAccess(governing, model, cancellationToken) is { } union
        && new UnionCasePatterns(model, union).Expressible(inner)
        && model.GetDeclaredSymbol(
            (SingleVariableDesignationSyntax)pattern.Designation,
            cancellationToken
        )
            is ILocalSymbol local
        && SymbolEqualityComparer.Default.Equals(
            model.GetSymbolInfo(variable, cancellationToken).Symbol,
            local
        )
        && model.GetSymbolInfo(holder, cancellationToken).Symbol is IPropertySymbol member
            ? new LayeredUnionMatch(outer, pattern, local, member, inner, union)
            : null;
}
