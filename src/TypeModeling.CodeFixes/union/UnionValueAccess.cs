using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.CodeFixes.Union;

/// <summary>C# 15 より前の版の union への照合を Value への照合に書き換える規則</summary>
/// <remarks>
/// 照合の対象 E への .Value の追加(E が union の nullable か参照型のときの ?.Value)と各 pattern の <c>{ Value: P }</c> の P への戻し
/// 型を確かめる pattern と捨てる pattern のそのままの Value への当て
/// 他の pattern を持つ照合と入れ子の位置の pattern の書き換えの省略
/// </remarks>
internal static class UnionValueAccess
{
    /// <summary>診断の位置の照合を書き換える code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <param name="title">code action の題</param>
    /// <param name="equivalenceKey">code action の equivalence key</param>
    /// <returns>登録の完了</returns>
    internal static async Task Register(CodeFixContext context, string title, string equivalenceKey)
    {
        var root = await context
            .Document.GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        var model = await context
            .Document.GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if (
            root is null
            || model is null
            || Matching(root.FindNode(context.Span, getInnermostNodeForTie: true))
                is not { } matching
            || Rewrite(matching, model, context.CancellationToken) is not { } rewritten
        )
            return;

        context.RegisterCodeFix(
            CodeAction.Create(
                title,
                _ =>
                    Task.FromResult(
                        context.Document.WithSyntaxRoot(root.ReplaceNode(matching, rewritten))
                    ),
                equivalenceKey
            ),
            context.Diagnostics
        );
    }

    /// <summary>診断の位置の pattern を照合の一番上の pattern に持つ照合</summary>
    /// <param name="node">診断の位置の構文</param>
    /// <returns>switch 式か switch 文か is の pattern か型の演算子
    /// 入れ子の位置のときの null</returns>
    private static SyntaxNode? Matching(SyntaxNode node)
    {
        var current =
            node.FirstAncestorOrSelf<SubpatternSyntax>()
                is {
                    Parent: PropertyPatternClauseSyntax { Parent: RecursivePatternSyntax holder }
                } subpattern
            && subpattern.ExpressionColon?.Expression.Span.Contains(node.Span) == true
                ? holder
                : node;
        while (
            current is not PatternSyntax
            && current.Parent is { } parent
            && !IsTypeOperand(current)
            && parent is not CaseSwitchLabelSyntax
        )
            current = parent;

        while (
            current.Parent
                is ParenthesizedPatternSyntax
                    or UnaryPatternSyntax
                    or BinaryPatternSyntax
        )
            current = current.Parent;

        return current.Parent switch
        {
            SwitchExpressionArmSyntax { Parent: SwitchExpressionSyntax switchExpression } =>
                switchExpression,
            SwitchLabelSyntax { Parent.Parent: SwitchStatementSyntax switchStatement } =>
                switchStatement,
            IsPatternExpressionSyntax isPattern => isPattern,
            BinaryExpressionSyntax isType when IsTypeOperand(current) => isType,
            _ => null,
        };
    }

    /// <summary>構文が is の型の演算子の型かの判定</summary>
    /// <param name="node">構文</param>
    /// <returns>is の右辺なら true</returns>
    private static bool IsTypeOperand(SyntaxNode node) =>
        node.Parent is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression } isType
        && isType.Right == node;

    /// <summary>union への照合と同じ値に当たる Value への照合</summary>
    /// <param name="matching">元の tree の照合</param>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>対象に .Value を足して pattern を戻した照合
    /// 書き換えられないときの null</returns>
    private static SyntaxNode? Rewrite(
        SyntaxNode matching,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var governing = matching switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression.GoverningExpression,
            SwitchStatementSyntax switchStatement => switchStatement.Expression,
            IsPatternExpressionSyntax isPattern => isPattern.Expression,
            _ => ((BinaryExpressionSyntax)matching).Left,
        };
        if (
            model.GetTypeInfo(governing, cancellationToken).Type is not { } type
            || TypeLineage.WithoutNullable(type) is not INamedTypeSymbol union
            || !UnionTypeSet.IsUnion(union)
        )
            return null;

        return Rewrite(
            matching,
            new UnionValuePatterns(model, union, cancellationToken),
            ValueAccess(
                governing,
                conditional: !SymbolEqualityComparer.Default.Equals(type, union)
                    || type.IsReferenceType
            )
        );
    }

    /// <summary>対象を Value を読む式に替えて pattern を戻した照合</summary>
    /// <param name="matching">元の tree の照合</param>
    /// <param name="patterns">pattern の戻し方</param>
    /// <param name="access">照合の対象の Value を読む式</param>
    /// <returns>書き換えた照合
    /// どれかの pattern を戻せないときの null</returns>
    private static SyntaxNode? Rewrite(
        SyntaxNode matching,
        UnionValuePatterns patterns,
        ExpressionSyntax access
    ) =>
        matching switch
        {
            SwitchExpressionSyntax switchExpression => patterns.Unwrap(switchExpression.Arms)
                is { } arms
                ? switchExpression.WithGoverningExpression(access).WithArms(arms)
                : null,
            SwitchStatementSyntax switchStatement => patterns.Unwrap(switchStatement.Sections)
                is { } sections
                ? switchStatement.WithExpression(access).WithSections(sections)
                : null,
            IsPatternExpressionSyntax isPattern => patterns.Unwrap(
                isPattern.Pattern,
                operand: false
            )
                is { } unwrapped
                ? isPattern.WithExpression(access).WithPattern(unwrapped)
                : null,
            BinaryExpressionSyntax isType => patterns.TestsCase(isType.Right)
                ? isType.WithLeft(access)
                : null,
            _ => null,
        };

    /// <summary>照合の対象の Value を読む式</summary>
    /// <param name="governing">元の照合の対象 E</param>
    /// <param name="conditional">E が null を取りうるなら true</param>
    /// <returns><c>E.Value</c> か <c>E?.Value</c>
    /// E が一次式でないときの括弧での包み</returns>
    private static ExpressionSyntax ValueAccess(ExpressionSyntax governing, bool conditional)
    {
        var receiver =
            governing.WithoutTrivia() is var bare
            && bare
                is IdentifierNameSyntax
                    or MemberAccessExpressionSyntax
                    or InvocationExpressionSyntax
                    or ElementAccessExpressionSyntax
                    or ParenthesizedExpressionSyntax
                    or ThisExpressionSyntax
                ? bare
                : SyntaxFactory.ParenthesizedExpression(bare);
        var name = SyntaxFactory.IdentifierName(UnionTypeSet.ValuePropertyName);
        ExpressionSyntax access = conditional
            ? SyntaxFactory.ConditionalAccessExpression(
                receiver,
                SyntaxFactory.MemberBindingExpression(name)
            )
            : SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                receiver,
                name
            );
        return access.WithTriviaFrom(governing);
    }
}
