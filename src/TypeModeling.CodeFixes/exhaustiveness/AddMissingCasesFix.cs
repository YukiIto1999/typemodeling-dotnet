using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Simplification;

namespace TypeModeling.CodeFixes.Exhaustiveness;

/// <summary>default 節が throw だけの switch 文に、扱わない case の節を足す</summary>
/// <remarks>
/// 入力の位置の葉ごとに <c>case Cat _: throw new global::System.NotImplementedException();</c>(enum は <c>case Color.Red:</c>)を
/// default 節の前に足す。型と member の名前は位置で簡約し、節の並びと字下げは default 節に合わせる
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddMissingCasesFix)), Shared]
public sealed class AddMissingCasesFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "扱わない case の節を throw の default 節の前に足す";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.AddMissingCases";

    /// <summary>足す節の本体</summary>
    private static readonly StatementSyntax Throw = SyntaxFactory.ParseStatement("throw new global::System.NotImplementedException();");

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD025"];

    /// <summary>文書と solution の全ての診断を一度に直す</summary>
    /// <returns>診断ごとの書き換えをまとめる既定の FixAll</returns>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>診断の位置の switch 文に節を足す code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了。足す葉が無ければ登録しない</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (model is null ||
            root?.FindNode(context.Span).FirstAncestorOrSelf<SwitchStatementSyntax>() is not { } statement ||
            statement.Sections.FirstOrDefault(section => section.Labels.Any(label => label is DefaultSwitchLabelSyntax)) is not { } fallback)
            return;

        var missing = MissingCases.Of(statement, model, context.CancellationToken);
        if (missing.IsEmpty)
            return;

        var layout = SectionLayout.Of(statement, fallback);
        var sections = statement.Sections.InsertRange(
            statement.Sections.IndexOf(fallback),
            missing.Select(leaf => SyntaxFactory.SwitchSection(
                SyntaxFactory.SingletonList(Label(leaf, layout)),
                SyntaxFactory.SingletonList(Throw.WithLeadingTrivia(layout.StatementLeading).WithTrailingTrivia(layout.StatementTrailing)))));
        context.RegisterCodeFix(
            CodeAction.Create(Title, _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(statement, statement.WithSections(sections)))), EquivalenceKey),
            context.Diagnostics);
    }

    /// <summary>葉の case のラベル</summary>
    /// <param name="leaf">足す葉</param>
    /// <param name="layout">default 節に合わせた trivia</param>
    /// <returns>型の葉は捨てる宣言の pattern、enum の member は定数のラベル。名前は簡約の対象にする</returns>
    private static SwitchLabelSyntax Label(MissingCase leaf, SectionLayout layout)
    {
        var keyword = SyntaxFactory.Token(layout.LabelLeading, SyntaxKind.CaseKeyword, SyntaxFactory.TriviaList(SyntaxFactory.Space));
        var colon = SyntaxFactory.Token(default, SyntaxKind.ColonToken, layout.ColonTrailing);
        if (leaf.IsConstant)
            return SyntaxFactory.CaseSwitchLabel(keyword, SyntaxFactory.ParseExpression(leaf.Name).WithAdditionalAnnotations(Simplifier.Annotation), colon);

        var type = SyntaxFactory.ParseTypeName(leaf.Name).WithTrailingTrivia(SyntaxFactory.Space).WithAdditionalAnnotations(Simplifier.Annotation);
        return SyntaxFactory.CasePatternSwitchLabel(keyword, SyntaxFactory.DeclarationPattern(type, SyntaxFactory.DiscardDesignation()), whenClause: null, colon);
    }
}
