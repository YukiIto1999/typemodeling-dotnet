using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.CodeFixes.Union;

/// <summary>partial コンストラクタの case の宣言を、partial void Case の宣言に書き換える</summary>
/// <remarks>
/// <c>public partial Pet(Cat value);</c> を <c>partial void Case(Cat value);</c> にする。属性と前後の trivia は保つ。
/// method に付けられない属性（<c>JsonConstructor</c> など）を持つコンストラクタは、属性の意味を保てないので書き換えない
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateUnionPartialConstructorFormFix)), Shared]
public sealed class MigrateUnionPartialConstructorFormFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "partial コンストラクタの case を partial void Case の宣言に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.MigrateUnionPartialConstructorForm";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD304"];

    /// <summary>文書と solution の全ての診断を一度に直す</summary>
    /// <returns>診断ごとの書き換えをまとめる既定の FixAll</returns>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>診断の位置のコンストラクタを書き換える code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root?.FindNode(context.Span).FirstAncestorOrSelf<ConstructorDeclarationSyntax>() is not { ParameterList.Parameters: { Count: 1 } parameters } constructor ||
            parameters[0].Modifiers.Any(modifier => !modifier.IsKind(SyntaxKind.InKeyword)))
            return;

        context.RegisterCodeFix(
            CodeAction.Create(Title, _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(constructor, CaseMethod(constructor)))), EquivalenceKey),
            context.Diagnostics);
    }

    /// <summary>コンストラクタと同じ引数の partial void Case の宣言</summary>
    /// <param name="constructor">case 型を宣言する partial コンストラクタ</param>
    /// <returns>属性と前後の trivia を保った partial method の宣言</returns>
    private static MethodDeclarationSyntax CaseMethod(ConstructorDeclarationSyntax constructor) =>
        SyntaxFactory.MethodDeclaration(
                constructor.AttributeLists,
                SyntaxFactory.TokenList(
                    SyntaxFactory.Token(
                        constructor.AttributeLists.Count > 0 ? constructor.Modifiers[0].LeadingTrivia : default,
                        SyntaxKind.PartialKeyword,
                        SyntaxFactory.TriviaList(SyntaxFactory.Space))),
                SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)).WithTrailingTrivia(SyntaxFactory.Space),
                explicitInterfaceSpecifier: null,
                SyntaxFactory.Identifier("Case"),
                typeParameterList: null,
                constructor.ParameterList,
                constraintClauses: default,
                body: null,
                expressionBody: null,
                constructor.SemicolonToken)
            .WithLeadingTrivia(constructor.GetLeadingTrivia());
}
