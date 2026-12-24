using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Simplification;

namespace TypeModeling.CodeFixes.Exhaustiveness;

/// <summary>網羅の意図の switch 文への扱わない case の節の追加</summary>
/// <remarks>
/// 入力の位置の葉ごとの <c>case Cat _: throw new global::System.NotImplementedException();</c>(enum は <c>case Color.Red:</c>)の追加
/// default 節が throw だけの文での default 節の前への追加と default 節の無い文での最後の節の後への追加
/// 型と member の名前の位置での簡約
/// 節の並びと字下げの default 節か最後の節への合わせ
/// 節の無い文の整形への委任
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddMissingCasesFix)), Shared]
public sealed class AddMissingCasesFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "扱わない case の節を足す";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.AddMissingCases";

    /// <summary>足す節の本体</summary>
    private static readonly StatementSyntax Throw = SyntaxFactory.ParseStatement(
        "throw new global::System.NotImplementedException();"
    );

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } =
    ["TYPMOD025", "TYPMOD033"];

    /// <summary>文書と solution の全ての診断の一度での修正</summary>
    /// <returns>診断ごとの書き換えをまとめる既定の FixAll</returns>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>診断の位置の switch 文に節を足す code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了
    /// 足す葉が無いときの登録の省略</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context
            .Document.GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        var model = await context
            .Document.GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if (
            model is null
            || root?.FindNode(context.Span).FirstAncestorOrSelf<SwitchStatementSyntax>()
                is not { } statement
        )
            return;

        var missing = MissingCases.Of(statement, model, context.CancellationToken);
        if (missing.IsEmpty)
            return;

        var fallback = statement.Sections.FirstOrDefault(section =>
            section.Labels.Any(label => label is DefaultSwitchLabelSyntax)
        );
        var neighbour = fallback ?? statement.Sections.LastOrDefault();
        var layout = neighbour is null ? null : SectionLayout.Of(statement, neighbour);
        var added = missing.Select(leaf =>
            SyntaxFactory.SwitchSection(
                SyntaxFactory.SingletonList(Label(leaf, layout)),
                SyntaxFactory.SingletonList(
                    layout is null
                        ? Throw
                        : Throw
                            .WithLeadingTrivia(layout.StatementLeading)
                            .WithTrailingTrivia(layout.StatementTrailing)
                )
            )
        );
        var sections = fallback is null
            ? statement.Sections.AddRange(added)
            : statement.Sections.InsertRange(statement.Sections.IndexOf(fallback), added);
        var rewritten = layout is null
            ? statement.WithSections(sections).WithAdditionalAnnotations(Formatter.Annotation)
            : statement.WithSections(sections);
        context.RegisterCodeFix(
            CodeAction.Create(
                Title,
                _ =>
                    Task.FromResult(
                        context.Document.WithSyntaxRoot(root.ReplaceNode(statement, rewritten))
                    ),
                EquivalenceKey
            ),
            context.Diagnostics
        );
    }

    /// <summary>葉の case のラベル</summary>
    /// <param name="leaf">足す葉</param>
    /// <param name="layout">default 節か最後の節に合わせた trivia
    /// 節の無い文のときの null</param>
    /// <returns>型の葉での捨てる宣言の pattern か enum の member での定数のラベル
    /// 名前は簡約の対象</returns>
    private static SwitchLabelSyntax Label(MissingCase leaf, SectionLayout? layout)
    {
        var keyword = layout is null
            ? SyntaxFactory.Token(SyntaxKind.CaseKeyword).WithTrailingTrivia(SyntaxFactory.Space)
            : SyntaxFactory.Token(
                layout.LabelLeading,
                SyntaxKind.CaseKeyword,
                SyntaxFactory.TriviaList(SyntaxFactory.Space)
            );
        var colon = layout is null
            ? SyntaxFactory.Token(SyntaxKind.ColonToken)
            : SyntaxFactory.Token(default, SyntaxKind.ColonToken, layout.ColonTrailing);
        if (leaf.IsConstant)
            return SyntaxFactory.CaseSwitchLabel(
                keyword,
                SyntaxFactory
                    .ParseExpression(leaf.Name)
                    .WithAdditionalAnnotations(Simplifier.Annotation),
                colon
            );

        var type = SyntaxFactory
            .ParseTypeName(leaf.Name)
            .WithTrailingTrivia(SyntaxFactory.Space)
            .WithAdditionalAnnotations(Simplifier.Annotation);
        return SyntaxFactory.CasePatternSwitchLabel(
            keyword,
            SyntaxFactory.DeclarationPattern(type, SyntaxFactory.DiscardDesignation()),
            whenClause: null,
            colon
        );
    }
}
