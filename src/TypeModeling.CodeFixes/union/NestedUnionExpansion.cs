using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>外側の照合の arm と節の展開</summary>
/// <param name="outer">外側の union の pattern の移し方</param>
/// <param name="layers">層の arm か節ごとの層</param>
/// <param name="model">元の tree の semantic model</param>
/// <param name="cancellationToken">取り消しの token</param>
internal sealed class NestedUnionExpansion(
    UnionPatternMigration outer,
    Dictionary<SyntaxNode, LayeredUnionMatch> layers,
    SemanticModel model,
    CancellationToken cancellationToken)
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

        return switchExpression.WithArms(SyntaxFactory.SeparatedList<SwitchExpressionArmSyntax>(arms));
    }

    /// <summary>層の arm の内側の arm ごとの arm の追加</summary>
    /// <param name="arm">元の tree の層の arm</param>
    /// <param name="separator">層の arm の後ろの comma
    /// 無いときの既定値</param>
    /// <param name="layer">arm の層</param>
    /// <param name="arms">外側の arm と comma の並び</param>
    private void ExpandArm(SwitchExpressionArmSyntax arm, SyntaxToken separator, LayeredUnionMatch layer, List<SyntaxNodeOrToken> arms)
    {
        var inner = (SwitchExpressionSyntax)layer.Inner;
        var migration = new UnionPatternMigration(model, layer.Union);
        var width = UnionPatternSyntax.Column(inner.Arms[0].SpanStart, inner) - UnionPatternSyntax.Column(arm.SpanStart, arm);
        var last = inner.Arms.Count - 1;
        for (var index = 0; index <= last; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var innerArm = inner.Arms[index];
            var used = LayeredUnionMatching.Uses(innerArm.WhenClause, layer.Variable, model) || LayeredUnionMatching.Uses(innerArm.Expression, layer.Variable, model);
            var expanded = UnionPatternSyntax.Dedent(innerArm, width);
            expanded = expanded.WithPattern(Pattern(layer, migration.Rewrite(innerArm.Pattern), used).WithTriviaFrom(expanded.Pattern));
            var innerSeparator = Separator(inner.Arms, index);
            Add(
                arms,
                index == 0 ? expanded.WithLeadingTrivia(arm.GetLeadingTrivia()) : expanded,
                index < last ? innerSeparator : Closing(separator, innerSeparator));
        }
    }

    /// <summary>arm の後ろの comma</summary>
    /// <param name="arms">arm の並び</param>
    /// <param name="index">arm の位置</param>
    /// <returns>comma
    /// 無いときの既定値</returns>
    private static SyntaxToken Separator(SeparatedSyntaxList<SwitchExpressionArmSyntax> arms, int index) =>
        index < arms.SeparatorCount ? arms.GetSeparator(index) : default;

    /// <summary>展開した最後の arm の後ろの comma</summary>
    /// <param name="separator">層の arm の後ろの comma</param>
    /// <param name="innerSeparator">内側の最後の arm の後ろの comma</param>
    /// <returns>外側の comma に内側の comma の後ろの trivia を付けたもの
    /// 片方だけのときのその comma</returns>
    private static SyntaxToken Closing(SyntaxToken separator, SyntaxToken innerSeparator)
    {
        if (separator.IsKind(SyntaxKind.None))
            return innerSeparator;

        return innerSeparator.IsKind(SyntaxKind.None) ? separator : separator.WithTrailingTrivia(innerSeparator.TrailingTrivia);
    }

    /// <summary>arm と後ろの comma の追加</summary>
    /// <param name="arms">arm と comma の並び</param>
    /// <param name="arm">arm</param>
    /// <param name="separator">comma
    /// 無いときの既定値</param>
    private static void Add(List<SyntaxNodeOrToken> arms, SwitchExpressionArmSyntax arm, SyntaxToken separator)
    {
        arms.Add(arm);
        if (!separator.IsKind(SyntaxKind.None))
            arms.Add(separator);
    }

    /// <summary>層の節を展開して他の節のラベルを移した switch 文</summary>
    /// <param name="switchStatement">元の tree の外側の switch 文</param>
    /// <returns>節を書き換えた switch 文</returns>
    internal SwitchStatementSyntax Sections(SwitchStatementSyntax switchStatement) =>
        switchStatement.WithSections(SyntaxFactory.List(switchStatement.Sections.SelectMany(section =>
            layers.TryGetValue(section, out var layer)
                ? ExpandSection(section, layer)
                : [section.WithLabels(SyntaxFactory.List(section.Labels.Select(outer.Rewrite)))])));

    /// <summary>層の節の内側の節ごとの節</summary>
    /// <param name="section">元の tree の層の節</param>
    /// <param name="layer">節の層</param>
    /// <returns>内側の節の文を持つ節
    /// 内側の default の節は最後</returns>
    private List<SwitchSectionSyntax> ExpandSection(SwitchSectionSyntax section, LayeredUnionMatch layer)
    {
        var inner = (SwitchStatementSyntax)layer.Inner;
        var migration = new UnionPatternMigration(model, layer.Union);
        var width = inner.Sections.Count == 0 ? 0 : UnionPatternSyntax.Column(inner.Sections[0].SpanStart, inner) - UnionPatternSyntax.Column(section.SpanStart, section);
        var expanded = inner.Sections
            .OrderBy(innerSection => innerSection.Labels.Any(label => label is DefaultSwitchLabelSyntax))
            .Select(innerSection =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var used = LayeredUnionMatching.Uses(innerSection, layer.Variable, model);
                var dedented = UnionPatternSyntax.Dedent(innerSection, width);
                var labels = innerSection.Labels.Select((label, index) => Label(label, layer, migration, used).WithTriviaFrom(dedented.Labels[index]));
                return SyntaxFactory.SwitchSection(SyntaxFactory.List<SwitchLabelSyntax>(labels), Statements(dedented.Statements));
            })
            .ToList();
        expanded[0] = expanded[0].WithLeadingTrivia(section.GetLeadingTrivia());
        return expanded;
    }

    /// <summary>内側のラベルを外側の照合に移したラベル</summary>
    /// <param name="label">元の tree の内側のラベル</param>
    /// <param name="layer">ラベルの層</param>
    /// <param name="migration">内側の union の pattern の移し方</param>
    /// <param name="used">節が外側の case の変数を使うなら true</param>
    /// <returns><c>case T { M: P } [d]:</c>
    /// default での <c>case T [d]:</c></returns>
    private CasePatternSwitchLabelSyntax Label(SwitchLabelSyntax label, LayeredUnionMatch layer, UnionPatternMigration migration, bool used)
    {
        var pattern = label switch
        {
            CasePatternSwitchLabelSyntax casePattern => Pattern(layer, migration.Rewrite(casePattern.Pattern), used),
            CaseSwitchLabelSyntax caseLabel => Pattern(layer, migration.Rewrite(caseLabel.Value), used),
            _ => Outer(layer, used ? layer.Pattern : SyntaxFactory.TypePattern(layer.Pattern.Type)),
        };
        return SyntaxFactory.CasePatternSwitchLabel(
            SyntaxFactory.Token(SyntaxKind.CaseKeyword).WithTrailingTrivia(SyntaxFactory.Space),
            pattern.WithoutTrivia(),
            (label as CasePatternSwitchLabelSyntax)?.WhenClause?.WithLeadingTrivia(SyntaxFactory.Space),
            SyntaxFactory.Token(SyntaxKind.ColonToken));
    }

    /// <summary>外側の case 型の member に内側の pattern を当てる外側の照合の pattern</summary>
    /// <param name="layer">層</param>
    /// <param name="inner">内側の union への pattern</param>
    /// <param name="used">内側が外側の case の変数を使うなら true</param>
    /// <returns><c>T { M: P } [d]</c> か <c>T(P) [d]</c></returns>
    private PatternSyntax Pattern(LayeredUnionMatch layer, PatternSyntax inner, bool used) =>
        Outer(layer, UnionPatternSyntax.Nested(layer.Pattern.Type, layer.Member.Name, Positional(layer), inner, used ? layer.Pattern.Designation : null));

    /// <summary>外側の union の値に当たる pattern</summary>
    /// <param name="layer">層</param>
    /// <param name="pattern">外側の case 型を確かめる pattern</param>
    /// <returns>case 型が union の case と互換のときのそのものか他の <c>{ Value: P }</c></returns>
    private PatternSyntax Outer(LayeredUnionMatch layer, PatternSyntax pattern) =>
        outer.Compatible(layer.Pattern.Type) ? pattern : UnionPatternSyntax.Wrap(pattern);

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
        var candidates = (model.GetTypeInfo(layer.Pattern.Type, cancellationToken).Type?.GetMembers("Deconstruct") ?? [])
            .OfType<IMethodSymbol>()
            .Where(method => !method.IsStatic && method.Parameters.Length == 1)
            .ToList();
        return candidates.Count == 1 &&
            candidates[0].Parameters[0] is { RefKind: RefKind.Out } parameter &&
            string.Equals(parameter.Name, layer.Member.Name, System.StringComparison.OrdinalIgnoreCase) &&
            SymbolEqualityComparer.Default.Equals(parameter.Type, layer.Member.Type) &&
            (candidates[0].IsImplicitlyDeclared || AssignsMember(candidates[0], parameter.Name, layer.Member.Name));
    }

    /// <summary>Deconstruct の本体が member を out の引数に代入するだけかの判定</summary>
    /// <param name="deconstruct">引数一つの Deconstruct</param>
    /// <param name="parameter">out の引数の名前</param>
    /// <param name="member">member の名前</param>
    /// <returns>本体が <c>p = M</c> か <c>p = this.M</c> の一つの代入なら true</returns>
    private static bool AssignsMember(IMethodSymbol deconstruct, string parameter, string member)
    {
        if (deconstruct.DeclaringSyntaxReferences is not { Length: 1 } references ||
            references[0].GetSyntax() is not MethodDeclarationSyntax declaration)
            return false;

        var assigned = declaration switch
        {
            { ExpressionBody.Expression: var expression } => expression,
            { Body.Statements: { Count: 1 } statements } when statements[0] is ExpressionStatementSyntax { Expression: var expression } => expression,
            _ => null,
        };
        return assigned is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: IdentifierNameSyntax left, Right: var right } &&
            left.Identifier.ValueText == parameter &&
            right switch
            {
                IdentifierNameSyntax name => name.Identifier.ValueText == member && parameter != member,
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax name } => name.Identifier.ValueText == member,
                _ => false,
            };
    }

    /// <summary>外側の switch に移す内側の節の文</summary>
    /// <param name="statements">字下げを直した内側の節の文</param>
    /// <returns>節の局所変数か局所関数を宣言するときの block に包んだ文か他のそのもの</returns>
    /// <remarks>switch の節の局所は switch の全ての節に見える範囲
    /// 外側の他の節との名前の衝突を避ける包み</remarks>
    private static SyntaxList<StatementSyntax> Statements(SyntaxList<StatementSyntax> statements) =>
        statements.Any(statement => statement is LocalDeclarationStatementSyntax or LocalFunctionStatementSyntax)
            ? SyntaxFactory.SingletonList<StatementSyntax>(SyntaxFactory.Block(statements).WithAdditionalAnnotations(Formatter.Annotation))
            : statements;
}
