using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Exhaustiveness;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>式が参照する union の Value の判定</summary>
internal static class UnionValueSubjects
{
    /// <summary>C# 15 の union への照合が読む union の member</summary>
    private static readonly string[] MatchingMembers =
    [
        UnionTypeSet.ValuePropertyName,
        "HasValue",
        "TryGetValue",
    ];

    /// <summary>式が参照する union の Value</summary>
    /// <param name="expression">判定する式</param>
    /// <param name="position">組の要素なら要素の位置</param>
    /// <param name="model">式の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>union 型の値の <c>E.Value</c> か union の中の <c>Value</c> か member provider への暗黙の変換の cast の <c>((U.IUnionMembers)u).Value</c>
    /// <c>E?.Value</c> と値として書けない base の <c>base.Value</c> は null
    /// 照合が読む union 自身の member の中の this の Value とそれ以外も null</returns>
    internal static UnionValueSubject? Of(
        ExpressionSyntax expression,
        int? position,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            !NamesValue(expression)
            || model.GetOperation(expression, cancellationToken)
                is not IPropertyReferenceOperation
                {
                    Instance: { Type: { } receiver } instance
                } reference
            || PositionCollector.UnionOfValue(reference) is not { } union
            || (
                instance is IInstanceReferenceOperation
                && ReadByMatching(
                    model.GetEnclosingSymbol(expression.SpanStart, cancellationToken),
                    union
                )
            )
        )
            return null;

        var qualifier = (expression as MemberAccessExpressionSyntax)?.Expression;
        if (qualifier is BaseExpressionSyntax)
            return null;

        if (SymbolEqualityComparer.Default.Equals(receiver, union))
            return new UnionValueSubject(
                expression,
                qualifier ?? SyntaxFactory.ThisExpression(),
                union,
                position
            );

        return
            qualifier is not null && ProviderCastOperand(qualifier, instance, union) is { } operand
            ? new UnionValueSubject(expression, operand, union, position)
            : null;
    }

    /// <summary>式が Value という名前の member を読むかの判定</summary>
    /// <param name="expression">判定する式</param>
    /// <returns><c>E.Value</c> か <c>Value</c> なら true</returns>
    private static bool NamesValue(ExpressionSyntax expression) =>
        expression switch
        {
            MemberAccessExpressionSyntax
            {
                RawKind: (int)SyntaxKind.SimpleMemberAccessExpression
            } access => access.Name.Identifier.ValueText,
            IdentifierNameSyntax name => name.Identifier.ValueText,
            _ => null,
        } == UnionTypeSet.ValuePropertyName;

    /// <summary>C# 15 の union への照合が読む union 自身の member の中かの判定</summary>
    /// <param name="enclosing">式を含む symbol</param>
    /// <param name="union">union</param>
    /// <returns>Value か HasValue か TryGetValue の本体の中なら true
    /// 理由: その中での this への照合の同じ member の限りない呼び出し</returns>
    private static bool ReadByMatching(ISymbol? enclosing, INamedTypeSymbol union)
    {
        while (
            enclosing is not null
            && !SymbolEqualityComparer.Default.Equals(
                enclosing.ContainingSymbol,
                union.OriginalDefinition
            )
        )
            enclosing = enclosing.ContainingSymbol;

        var member = enclosing is IMethodSymbol { AssociatedSymbol: { } property }
            ? property
            : enclosing;
        return member is not null
            && System.Array.IndexOf(MatchingMembers, member.MetadataName) >= 0;
    }

    /// <summary>member provider への cast の対象の union 型の式</summary>
    /// <param name="receiver">Value の左の式</param>
    /// <param name="instance">Value の左の operation</param>
    /// <param name="union">Value の union</param>
    /// <returns>左が union 型の式から member provider への暗黙の変換を書いた cast ならその対象
    /// 理由: 対象の union への照合と同じ Value の照合
    /// それ以外は null</returns>
    private static ExpressionSyntax? ProviderCastOperand(
        ExpressionSyntax receiver,
        IOperation instance,
        INamedTypeSymbol union
    )
    {
        while (receiver is ParenthesizedExpressionSyntax parenthesized)
            receiver = parenthesized.Expression;

        return
            receiver is CastExpressionSyntax cast
            && instance
                is IConversionOperation
                {
                    IsImplicit: false,
                    Conversion.IsImplicit: true,
                    Operand.Type: { } operand,
                    Type: { } provider
                }
            && SymbolEqualityComparer.Default.Equals(operand, union)
            && SymbolEqualityComparer.Default.Equals(provider, UnionTypeSet.MemberProvider(union))
            ? cast.Expression
            : null;
    }
}
