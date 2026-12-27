using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>外側の照合の arm と節の展開</summary>
/// <param name="outer">外側の union の pattern の移し方</param>
/// <param name="layers">層の arm か節ごとの層</param>
/// <param name="model">元の tree の semantic model</param>
/// <param name="cancellationToken">取り消しの token</param>
internal sealed partial class NestedUnionExpansion(
    UnionPatternMigration outer,
    Dictionary<SyntaxNode, LayeredUnionMatch> layers,
    SemanticModel model,
    CancellationToken cancellationToken
)
{
    /// <summary>層の arm を展開して他の arm の pattern を移した switch 式</summary>
    /// <param name="switchExpression">元の tree の外側の switch 式</param>
    /// <returns>arm を書き換えた switch 式</returns>
    internal SwitchExpressionSyntax Arms(SwitchExpressionSyntax switchExpression)
    {
        var arms = new List<SyntaxNodeOrToken>();
        for (var index = 0; index < switchExpression.Arms.Count; index++)
        {
            var arm = switchExpression.Arms[index];
            var separator = Separator(switchExpression.Arms, index);
            if (layers.TryGetValue(arm, out var layer))
                ExpandArm(arm, separator, layer, arms);
            else
                Add(arms, arm.WithPattern(outer.Rewrite(arm.Pattern)), separator);
        }

        return switchExpression.WithArms(
            SyntaxFactory.SeparatedList<SwitchExpressionArmSyntax>(arms)
        );
    }

    /// <summary>層の arm の内側の arm ごとの arm の追加</summary>
    /// <param name="arm">元の tree の層の arm</param>
    /// <param name="separator">層の arm の後ろの comma
    /// 無いときの既定値</param>
    /// <param name="layer">arm の層</param>
    /// <param name="arms">外側の arm と comma の並び</param>
    private void ExpandArm(
        SwitchExpressionArmSyntax arm,
        SyntaxToken separator,
        LayeredUnionMatch layer,
        List<SyntaxNodeOrToken> arms
    )
    {
        var inner = (SwitchExpressionSyntax)layer.Inner;
        var migration = new UnionPatternMigration(model, layer.Subject);
        var width =
            UnionPatternSyntax.Column(inner.Arms[0].SpanStart, inner)
            - UnionPatternSyntax.Column(arm.SpanStart, arm);
        var last = inner.Arms.Count - 1;
        var innerLast = Separator(inner.Arms, last);
        var (ending, dropped) = Ending(
            innerLast.IsKind(SyntaxKind.None)
                ? inner.Arms[last].GetTrailingTrivia()
                : innerLast.TrailingTrivia,
            separator.IsKind(SyntaxKind.None) ? arm.GetTrailingTrivia() : separator.TrailingTrivia
        );
        for (var index = 0; index <= last; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var innerArm = inner.Arms[index];
            var used =
                LayeredUnionMatching.Uses(innerArm.WhenClause, layer.Variable, model)
                || LayeredUnionMatching.Uses(innerArm.Expression, layer.Variable, model);
            var expanded = UnionPatternSyntax.Dedent(innerArm, width);
            expanded = expanded
                .WithPattern(
                    Separated(
                        Pattern(layer, migration.Rewrite(innerArm.Pattern), used)
                            .WithTriviaFrom(expanded.Pattern),
                        expanded.WhenClause
                    )
                )
                .WithAdditionalAnnotations(layer.Part);
            if (index == 0)
                expanded = expanded.WithLeadingTrivia(
                    Leading(
                        arm,
                        inner.OpenBraceToken,
                        inner.CloseBraceToken,
                        dropped.Concat(inner.Arms[0].GetLeadingTrivia())
                    )
                );
            if (index < last)
                Add(arms, expanded, Separator(inner.Arms, index));
            else if (innerLast.IsKind(SyntaxKind.None) && separator.IsKind(SyntaxKind.None))
                Add(arms, expanded.WithTrailingTrivia(ending), default);
            else
                Add(
                    arms,
                    innerLast.IsKind(SyntaxKind.None) ? expanded.WithoutTrailingTrivia() : expanded,
                    SyntaxFactory.Token(
                        BeforeComma(innerLast, arm, separator),
                        SyntaxKind.CommaToken,
                        ending
                    )
                );
        }
    }

    /// <summary>arm の後ろの comma</summary>
    /// <param name="arms">arm の並び</param>
    /// <param name="index">arm の位置</param>
    /// <returns>comma
    /// 無いときの既定値</returns>
    private static SyntaxToken Separator(
        SeparatedSyntaxList<SwitchExpressionArmSyntax> arms,
        int index
    ) => index < arms.SeparatorCount ? arms.GetSeparator(index) : default;

    /// <summary>arm と後ろの comma の追加</summary>
    /// <param name="arms">arm と comma の並び</param>
    /// <param name="arm">arm</param>
    /// <param name="separator">comma
    /// 無いときの既定値</param>
    private static void Add(
        List<SyntaxNodeOrToken> arms,
        SwitchExpressionArmSyntax arm,
        SyntaxToken separator
    )
    {
        arms.Add(arm);
        if (!separator.IsKind(SyntaxKind.None))
            arms.Add(separator);
    }

    /// <summary>外側の case 型の member に内側の pattern を当てる外側の照合の pattern</summary>
    /// <param name="layer">層</param>
    /// <param name="inner">内側の union への pattern</param>
    /// <param name="used">内側が外側の case の変数を使うなら true</param>
    /// <returns><c>T { M: P } [d]</c> か <c>T(P) [d]</c></returns>
    private RecursivePatternSyntax Pattern(
        LayeredUnionMatch layer,
        PatternSyntax inner,
        bool used
    ) =>
        UnionPatternSyntax.Nested(
            layer.Pattern.Type,
            layer.Member.Name,
            Positional(layer),
            inner,
            used ? layer.Pattern.Designation : null
        );

    /// <summary>後ろの when と続かない pattern</summary>
    /// <param name="pattern">展開した arm かラベルの pattern</param>
    /// <param name="condition">pattern の後ろの when
    /// 無いときの null</param>
    /// <returns>when との間に空白か改行の無いときの空白を足した pattern</returns>
    /// <remarks>元の pattern での <c>"x"when</c> と <c>{ }when</c> の形</remarks>
    private static PatternSyntax Separated(PatternSyntax pattern, WhenClauseSyntax? condition) =>
        condition is null || pattern.HasTrailingTrivia
            ? pattern
            : pattern.WithTrailingTrivia(SyntaxFactory.Space);

    /// <summary>外側の case 型が member を一つの位置で取り出すかの判定</summary>
    /// <param name="layer">層</param>
    /// <returns>
    /// true の条件: case 型の引数一つの Deconstruct が一つだけでその out の引数が member と同じ名前と型
    /// かつ Deconstruct が record の合成したものか本体が member を out の引数に代入するだけのとき
    /// </returns>
    /// <remarks>他の本体の Deconstruct は member と違う値を返しうる形
    /// 位置の pattern にしたときの照合する値の変化</remarks>
    private bool Positional(LayeredUnionMatch layer)
    {
        var candidates = (
            model.GetTypeInfo(layer.Pattern.Type, cancellationToken).Type?.GetMembers("Deconstruct")
            ?? []
        )
            .OfType<IMethodSymbol>()
            .Where(method => !method.IsStatic && method.Parameters.Length == 1)
            .ToList();
        return candidates.Count == 1
            && candidates[0].Parameters[0] is { RefKind: RefKind.Out } parameter
            && string.Equals(
                parameter.Name,
                layer.Member.Name,
                System.StringComparison.OrdinalIgnoreCase
            )
            && SymbolEqualityComparer.Default.Equals(parameter.Type, layer.Member.Type)
            && (
                candidates[0].IsImplicitlyDeclared
                || AssignsMember(candidates[0], parameter.Name, layer.Member.Name)
            );
    }

    /// <summary>Deconstruct の本体が member を out の引数に代入するだけかの判定</summary>
    /// <param name="deconstruct">引数一つの Deconstruct</param>
    /// <param name="parameter">out の引数の名前</param>
    /// <param name="member">member の名前</param>
    /// <returns>本体が <c>p = M</c> か <c>p = this.M</c> の一つの代入なら true</returns>
    private static bool AssignsMember(IMethodSymbol deconstruct, string parameter, string member)
    {
        if (
            deconstruct.DeclaringSyntaxReferences is not { Length: 1 } references
            || references[0].GetSyntax() is not MethodDeclarationSyntax declaration
        )
            return false;

        var assigned = declaration switch
        {
            { ExpressionBody.Expression: var expression } => expression,
            { Body.Statements: { Count: 1 } statements }
                when statements[0] is ExpressionStatementSyntax { Expression: var expression } =>
                expression,
            _ => null,
        };
        return assigned
                is AssignmentExpressionSyntax
                {
                    RawKind: (int)SyntaxKind.SimpleAssignmentExpression,
                    Left: IdentifierNameSyntax left,
                    Right: var right
                }
            && left.Identifier.ValueText == parameter
            && right switch
            {
                IdentifierNameSyntax name => name.Identifier.ValueText == member
                    && parameter != member,
                MemberAccessExpressionSyntax
                {
                    Expression: ThisExpressionSyntax,
                    Name: IdentifierNameSyntax name
                } => name.Identifier.ValueText == member,
                _ => false,
            };
    }
}
