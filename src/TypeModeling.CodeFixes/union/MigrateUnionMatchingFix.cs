using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>union の Value への照合の C# 15 の union への照合への書き換え</summary>
/// <remarks>
/// <c>E.Value switch</c> と <c>switch (E.Value)</c> と <c>E.Value is P</c> と組の要素の <c>(E.Value, x) switch</c> の .Value の除去
/// case の値に当たる型を確かめる pattern はそのまま
/// 他の pattern は <c>{ Value: P }</c> に包んだ同じ値への当て
/// 組での Value の位置の pattern の同じ書き換え
/// 要素の名前が外れるための位置の pattern の名前の除去
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateUnionMatchingFix)), Shared]
public sealed class MigrateUnionMatchingFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = ".Value を外し、case の値を unwrap しない pattern を { Value: p } に包む";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.MigrateUnionMatching";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD302"];

    /// <summary>文書と solution の全ての診断の一度での修正</summary>
    /// <returns>診断ごとの書き換えをまとめる既定の FixAll</returns>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>診断の位置の照合を書き換える code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || model is null ||
            root.FindNode(context.Span, getInnermostNodeForTie: true).FirstAncestorOrSelf<MemberAccessExpressionSyntax>() is not { } access ||
            UnionValueMatching.Matching(access) is not { } matching ||
            UnionValueMatching.Of(matching, model, context.CancellationToken) is not { } match)
            return;

        context.RegisterCodeFix(
            CodeAction.Create(
                Title,
                cancellationToken => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(matching, Rewrite(matching, match, model, cancellationToken)))),
                EquivalenceKey),
            context.Diagnostics);
    }

    /// <summary>Value への照合と同じ値に当たる union への照合</summary>
    /// <param name="matching">元の tree の照合の構文</param>
    /// <param name="match">照合する Value と union</param>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>.Value を外して pattern を移した照合</returns>
    internal static SyntaxNode Rewrite(SyntaxNode matching, UnionValueMatch match, SemanticModel model, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!match.Direct)
            return RewriteTuple(matching, match, model);

        var migration = new UnionPatternMigration(model, match.Union);
        var governing = UnionPatternSyntax.WithoutValue(match.Subjects[0]);
        return matching switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression
                .WithArms(SyntaxFactory.SeparatedList(
                    switchExpression.Arms.Select(arm => arm.WithPattern(migration.Rewrite(arm.Pattern))),
                    switchExpression.Arms.GetSeparators()))
                .WithGoverningExpression(governing),
            SwitchStatementSyntax switchStatement => switchStatement
                .WithSections(SyntaxFactory.List(switchStatement.Sections.Select(section =>
                    section.WithLabels(SyntaxFactory.List(section.Labels.Select(migration.Rewrite))))))
                .WithExpression(governing),
            IsPatternExpressionSyntax isPattern => isPattern
                .WithPattern(migration.Rewrite(isPattern.Pattern))
                .WithExpression(governing),
            BinaryExpressionSyntax { Right: TypeSyntax type } isType when migration.Compatible(type) => isType.WithLeft(governing),
            BinaryExpressionSyntax { Right: TypeSyntax type } isType => SyntaxFactory.IsPatternExpression(
                    governing,
                    isType.OperatorToken,
                    UnionPatternSyntax.Wrap(SyntaxFactory.TypePattern(type)))
                .WithTriviaFrom(isType),
            _ => matching,
        };
    }

    /// <summary>組の要素の Value への照合と同じ値に当たる要素を union にした組への照合</summary>
    /// <param name="matching">元の tree の照合の構文</param>
    /// <param name="match">照合する組の要素の Value と union</param>
    /// <param name="model">元の tree の semantic model</param>
    /// <returns>要素の .Value を外して Value の位置の pattern を移した照合</returns>
    private static SyntaxNode RewriteTuple(SyntaxNode matching, UnionValueMatch match, SemanticModel model)
    {
        var migrations = match.Subjects.ToDictionary(subject => subject.Position.GetValueOrDefault(), subject => new UnionPatternMigration(model, subject.Union));
        return matching switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression
                .WithArms(SyntaxFactory.SeparatedList(
                    switchExpression.Arms.Select(arm => arm.WithPattern(RewriteElements(arm.Pattern, migrations))),
                    switchExpression.Arms.GetSeparators()))
                .WithGoverningExpression(WithoutValues((TupleExpressionSyntax)switchExpression.GoverningExpression, match.Subjects)),
            SwitchStatementSyntax switchStatement => switchStatement
                .WithSections(SyntaxFactory.List(switchStatement.Sections.Select(section =>
                    section.WithLabels(SyntaxFactory.List(section.Labels.Select(label =>
                        label is CasePatternSwitchLabelSyntax casePattern ? casePattern.WithPattern(RewriteElements(casePattern.Pattern, migrations)) : label))))))
                .WithExpression(WithoutValues((TupleExpressionSyntax)switchStatement.Expression, match.Subjects)),
            IsPatternExpressionSyntax isPattern => isPattern
                .WithPattern(RewriteElements(isPattern.Pattern, migrations))
                .WithExpression(WithoutValues((TupleExpressionSyntax)isPattern.Expression, match.Subjects)),
            _ => matching,
        };
    }

    /// <summary>Value の位置の .Value を外した組</summary>
    /// <param name="tuple">元の tree の照合の対象の組</param>
    /// <param name="subjects">組の要素の Value</param>
    /// <returns>Value の要素を union にした組</returns>
    private static TupleExpressionSyntax WithoutValues(TupleExpressionSyntax tuple, ImmutableArray<UnionValueSubject> subjects) =>
        tuple.WithArguments(SyntaxFactory.SeparatedList(
            tuple.Arguments.Select((argument, position) => subjects.FirstOrDefault(subject => subject.Position == position) is { } subject
                ? argument.WithExpression(UnionPatternSyntax.WithoutValue(subject))
                : argument),
            tuple.Arguments.GetSeparators()));

    /// <summary>組への pattern の Value の位置の pattern を union への pattern に移した pattern</summary>
    /// <param name="pattern">元の tree の組への pattern</param>
    /// <param name="migrations">Value の位置とその union への pattern の書き換え</param>
    /// <returns>位置で照合する pattern の Value の位置を書き換えて名前を外した pattern
    /// 破棄はそのまま</returns>
    private static PatternSyntax RewriteElements(PatternSyntax pattern, Dictionary<int, UnionPatternMigration> migrations) =>
        pattern switch
        {
            ParenthesizedPatternSyntax parenthesized => parenthesized.WithPattern(RewriteElements(parenthesized.Pattern, migrations)),
            UnaryPatternSyntax unary => unary.WithPattern(RewriteElements(unary.Pattern, migrations)),
            BinaryPatternSyntax binary => binary.WithLeft(RewriteElements(binary.Left, migrations)).WithRight(RewriteElements(binary.Right, migrations)),
            RecursivePatternSyntax { PositionalPatternClause: { } clause } recursive => recursive.WithPositionalPatternClause(clause.WithSubpatterns(SyntaxFactory.SeparatedList(
                clause.Subpatterns.Select((subpattern, position) => migrations.TryGetValue(position, out var migration)
                    ? subpattern.WithNameColon(null).WithPattern(migration.Rewrite(subpattern.Pattern).WithLeadingTrivia(subpattern.GetLeadingTrivia()))
                    : subpattern),
                clause.Subpatterns.GetSeparators()))),
            _ => pattern,
        };
}
