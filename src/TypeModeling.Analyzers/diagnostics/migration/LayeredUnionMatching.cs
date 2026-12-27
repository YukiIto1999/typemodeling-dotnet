using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>外側の case を束縛しその member の union を照合する層</summary>
/// <param name="Outer">層の arm か switch 文の節</param>
/// <param name="Pattern">外側の case を束縛する宣言の pattern</param>
/// <param name="Variable">外側の case を束縛した変数</param>
/// <param name="Member">内側の union を持つ property</param>
/// <param name="Inner">内側の switch 式か switch 文</param>
/// <param name="Subject">内側の照合の対象</param>
public sealed record LayeredUnionMatch(
    SyntaxNode Outer,
    DeclarationPatternSyntax Pattern,
    ILocalSymbol Variable,
    IPropertySymbol Member,
    SyntaxNode Inner,
    UnionValueSubject Subject
);

/// <summary>層を持つ外側の照合</summary>
/// <param name="Subject">外側の照合の対象</param>
/// <param name="Layers">層になった arm か節</param>
public sealed record LayeredUnionMatches(
    UnionValueSubject Subject,
    ImmutableArray<LayeredUnionMatch> Layers
);

/// <summary>一つの入れ子の pattern に書き換えられる層になった union の照合の判定</summary>
/// <remarks>
/// 外側と内側の照合の対象: union の Value か C# 15 の union の値そのもの
/// switch 式での層: when の無い <c>T d => d.M.Value switch { … }</c> の arm
/// switch 文での層: 節が [<c>case T d:</c> の一つのラベル・内側の switch・break] のもの
/// break の無い節の層: 内側の全ての値の節が switch の外へ抜けるもの
/// 層としないもの: 内側の switch 文が goto case か goto default を含むもの
/// 層としないもの: ラベルを複数持つ節が d を使うもの
/// 層としないもの: 内側が union の全ての値を覆わず外側の後の arm か節が T の値に合いうるもの
/// 理由: 内側のどの節にも合わない値の外側の switch からの脱出か例外と一つの入れ子の pattern での外側の後の節への進行の違い
/// 層としないもの: 内側の switch 式の arm の値が内側の型への変換で変わるもの
/// 理由: 一つの入れ子の pattern での arm の値の外側の型への直接の変換
/// 層としないもの: 前処理の指示を含むもの
/// 理由: 展開で捨てる構文の前後の指示の片方だけの消失
/// </remarks>
public static partial class LayeredUnionMatching
{
    /// <summary>switch 式か switch 文の層になった arm と節</summary>
    /// <param name="node">外側の switch 式か switch 文</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>外側の照合と層
    /// 層が無いか goto case を含む switch 文なら null</returns>
    public static LayeredUnionMatches? Of(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            node is SwitchStatementSyntax statement && UnionValueMatching.HasGotoCase(statement)
            || Subject(node, model, cancellationToken) is not { } subject
        )
            return null;

        ImmutableArray<LayeredUnionMatch> layers = node switch
        {
            SwitchExpressionSyntax switchExpression =>
            [
                .. switchExpression
                    .Arms.Select(arm => Arm(arm, subject, model, cancellationToken))
                    .OfType<LayeredUnionMatch>(),
            ],
            SwitchStatementSyntax switchStatement =>
            [
                .. switchStatement
                    .Sections.Select(section => Section(section, subject, model, cancellationToken))
                    .OfType<LayeredUnionMatch>(),
            ],
            _ => [],
        };
        return layers.IsEmpty ? null : new LayeredUnionMatches(subject, layers);
    }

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

    /// <summary>照合の対象の union</summary>
    /// <param name="node">switch 式か switch 文</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>対象が union の Value か union の値で全ての pattern を C# 15 の union への照合で書けるときの対象
    /// それ以外は null</returns>
    private static UnionValueSubject? Subject(
        SyntaxNode node,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            node is not (SwitchExpressionSyntax or SwitchStatementSyntax)
            || UnionValueMatching.Governing(node) is not { } governing
        )
            return null;

        var subject = UnionValueSubjects.Of(governing, null, model, cancellationToken)
            ?? (
                model.GetTypeInfo(governing, cancellationToken).Type is INamedTypeSymbol type
                && UnionTypeSet.IsUnion(type)
                    ? new UnionValueSubject(governing, governing, type, null)
                    : null
            );
        return
            subject is not null
            && new UnionCasePatterns(model, subject.Union).Expressible(node)
            && (
                subject.MatchesUnion
                || UnionValueMatching.KeepsReachable(node, subject, model, cancellationToken)
            )
            ? subject
            : null;
    }

    /// <summary>外側の case を束縛する宣言の pattern</summary>
    /// <param name="pattern">外側の arm かラベルの pattern</param>
    /// <param name="subject">外側の照合の対象</param>
    /// <returns><c>T d</c> か union の値への照合の <c>{ Value: T d }</c> の <c>T d</c>
    /// それ以外は null</returns>
    private static DeclarationPatternSyntax? Declaration(
        PatternSyntax pattern,
        UnionValueSubject subject
    )
    {
        var bare =
            subject.MatchesUnion
            && pattern
                is RecursivePatternSyntax
                {
                    Type: null,
                    PositionalPatternClause: null,
                    PropertyPatternClause.Subpatterns: { Count: 1 } subpatterns,
                    Designation: null
                }
            && subpatterns[0].NameColon?.Name.Identifier.ValueText == UnionTypeSet.ValuePropertyName
                ? subpatterns[0].Pattern
                : pattern;
        return
            bare
                is DeclarationPatternSyntax
                {
                    Designation: SingleVariableDesignationSyntax
                } declaration
            ? declaration
            : null;
    }

    /// <summary>switch 式の層の arm</summary>
    /// <param name="arm">外側の arm</param>
    /// <param name="subject">外側の照合の対象</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>層なら層
    /// それ以外は null</returns>
    private static LayeredUnionMatch? Arm(
        SwitchExpressionArmSyntax arm,
        UnionValueSubject subject,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        arm
            is {
                WhenClause: null,
                Expression: SwitchExpressionSyntax { Arms.Count: > 0 } inner,
                Parent: SwitchExpressionSyntax outer
            }
        && Declaration(arm.Pattern, subject) is { } pattern
        && KeepsValues(inner, model, cancellationToken)
        && Layer(arm, pattern, inner, model, cancellationToken) is { } layer
        && !MayFallThrough(
            layer,
            [
                .. outer
                    .Arms.Where(other => other.SpanStart > arm.SpanStart)
                    .Select(other => MatchRows.Row(other, model, cancellationToken)),
            ],
            model,
            cancellationToken
        )
            ? layer
            : null;

    /// <summary>内側の switch 式の arm の値が外側の arm に移しても変わらないかの判定</summary>
    /// <param name="inner">内側の switch 式</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>内側の型が外側の型と同じか arm ごとに外側の型へ変換されるなら true
    /// 全ての arm の値が内側の型への変換を持たないか throw のときも true</returns>
    private static bool KeepsValues(
        SwitchExpressionSyntax inner,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        model.GetConversion(inner, cancellationToken)
            is { IsIdentity: true }
                or { IsSwitchExpression: true }
        || inner.Arms.All(arm =>
            arm.Expression is ThrowExpressionSyntax
            || model.GetConversion(arm.Expression, cancellationToken).IsIdentity
        );

    /// <summary>内側の照合の対象が外側の case の変数の member の union である層</summary>
    /// <param name="outer">外側の arm か節</param>
    /// <param name="pattern">外側の case を束縛する宣言の pattern</param>
    /// <param name="inner">内側の switch 式か switch 文</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>対象が <c>d.M.Value</c> か <c>d.M</c> なら層
    /// それ以外は null</returns>
    private static LayeredUnionMatch? Layer(
        SyntaxNode outer,
        DeclarationPatternSyntax pattern,
        SyntaxNode inner,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        !HasDirective(outer)
        && Subject(inner, model, cancellationToken) is { } subject
        && subject.Operand
            is MemberAccessExpressionSyntax
            {
                RawKind: (int)SyntaxKind.SimpleMemberAccessExpression,
                Expression: IdentifierNameSyntax variable
            } holder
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
            ? new LayeredUnionMatch(outer, pattern, local, member, inner, subject)
            : null;

    /// <summary>構文が前処理の指示を含むかの判定</summary>
    /// <param name="outer">外側の arm か節</param>
    /// <returns>構文の前を除いた範囲に指示があれば true</returns>
    private static bool HasDirective(SyntaxNode outer) =>
        outer.ContainsDirectives
        && outer
            .DescendantTrivia()
            .Any(trivia => trivia.IsDirective && trivia.SpanStart > outer.SpanStart);
}
