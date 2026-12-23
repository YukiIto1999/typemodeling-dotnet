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
using Microsoft.CodeAnalysis.Simplification;
using Microsoft.CodeAnalysis.Text;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>参照で比べる member が列だけの record と [Equatable] の型への列を要素で比べる Equals と GetHashCode の記述</summary>
/// <remarks>
/// TYPMOD031 と TYPMOD057 の修正
/// 書く条件と本文は <see cref="SequenceEquality"/>
/// 診断の位置の宣言の最後への既存の member と同じ字下げでの member の追加
/// FixAll での型 symbol ごとの集約と最初の宣言への一組だけの追加
/// 理由: partial の宣言ごとの追加による同じ member の重複
/// 本体の無い宣言への本体の付与
/// 型の名前と this の位置での簡約
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddSequenceEqualityFix)), Shared]
public sealed class AddSequenceEqualityFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    internal const string Title = "列の member を要素で比べる Equals と GetHashCode を書く";

    /// <summary>書き換えの equivalence key</summary>
    internal const string EquivalenceKey = "TypeModeling.AddSequenceEquality";

    /// <summary>本体の無い宣言と member の無い本体に使う字下げの一段</summary>
    private const string DefaultIndentUnit = "    ";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD031", "TYPMOD057"];

    /// <summary>範囲の診断の型ごとに一度だけの修正</summary>
    /// <returns>文書と project をまたいで一つの型の診断を一つの書き換えにまとめる FixAll</returns>
    public override FixAllProvider GetFixAllProvider() => SequenceEqualityFixAll.Instance;

    /// <summary>診断の位置の型に等価を書く code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了
    /// 書けない型への登録の省略</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var document = context.Document;
        var root = await document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || model is null || Plan(root, context.Span, model, context.CancellationToken) is not { } plan)
            return;

        foreach (var diagnostic in context.Diagnostics)
        {
            context.RegisterCodeFix(
                CodeAction.Create(Title, _ => Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(plan.Declaration, Insert(plan.Declaration, plan.Equality)))), EquivalenceKey),
                diagnostic);
        }
    }

    /// <summary>診断の位置の型の宣言と書く等価</summary>
    private static (TypeDeclarationSyntax Declaration, SequenceEquality Equality)? Plan(SyntaxNode root, TextSpan span, SemanticModel model, CancellationToken cancellationToken) =>
        Declaration(root, span, model, cancellationToken) is var (declaration, type) &&
        SequenceEquality.Of(type, model, declaration.SpanStart, cancellationToken) is { } equality
            ? (declaration, equality)
            : null;

    /// <summary>診断の位置を含む型の宣言とその型</summary>
    internal static (TypeDeclarationSyntax Declaration, INamedTypeSymbol Type)? Declaration(SyntaxNode root, TextSpan span, SemanticModel model, CancellationToken cancellationToken) =>
        root.FindToken(span.Start).Parent?.FirstAncestorOrSelf<TypeDeclarationSyntax>() is { } declaration &&
        model.GetDeclaredSymbol(declaration, cancellationToken) is { } type
            ? (declaration, type)
            : null;

    /// <summary>宣言の最後に Equals と GetHashCode を足した宣言</summary>
    /// <param name="declaration">書く型の宣言</param>
    /// <param name="equality">書く等価</param>
    /// <returns>既存の member と空行で分けて足した宣言
    /// 本体の無い宣言への本体の付与</returns>
    internal static TypeDeclarationSyntax Insert(TypeDeclarationSyntax declaration, SequenceEquality equality)
    {
        var endOfLine = declaration.DescendantTrivia().FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));
        var newLine = endOfLine.IsKind(SyntaxKind.EndOfLineTrivia) ? endOfLine.ToFullString() : CarriageReturnLineFeed.ToFullString();
        var typeIndent = Indentation(declaration.GetLeadingTrivia());
        var memberIndent = declaration.Members.Select(member => Indentation(member.GetLeadingTrivia())).FirstOrDefault(found => found.Length > typeIndent.Length && found.StartsWith(typeIndent, System.StringComparison.Ordinal))
            ?? typeIndent + DefaultIndentUnit;
        var unit = memberIndent.Substring(typeIndent.Length);
        var first = Separator(declaration.Members, newLine);
        var added = new[] { equality.EqualsMethod(), equality.HashCodeMethod() }
            .Select((lines, index) => Member(lines, index == 0 ? first : newLine, newLine, memberIndent, unit));
        if (!declaration.OpenBraceToken.IsKind(SyntaxKind.OpenBraceToken))
        {
            var semicolon = declaration.SemicolonToken;
            return declaration
                .WithSemicolonToken(default)
                .WithOpenBraceToken(Token(Indent(typeIndent).Insert(0, EndOfLine(newLine)), SyntaxKind.OpenBraceToken, TriviaList(EndOfLine(newLine))))
                .WithCloseBraceToken(Token(Indent(typeIndent), SyntaxKind.CloseBraceToken, semicolon.TrailingTrivia))
                .WithMembers(List(added));
        }

        if (declaration.Members.Count == 0 && !declaration.OpenBraceToken.TrailingTrivia.Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)))
            declaration = WithOpenBraceLine(declaration, typeIndent, newLine);

        var open = declaration.OpenBraceToken;
        var close = declaration.CloseBraceToken;
        if (close.LeadingTrivia.All(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)))
            close = close.WithLeadingTrivia(Indent(typeIndent));

        return declaration.WithOpenBraceToken(open).WithMembers(declaration.Members.AddRange(added)).WithCloseBraceToken(close);
    }

    /// <summary>member の無い一行の本体の開き括弧を宣言の字下げの行に置いた宣言</summary>
    /// <param name="declaration">本体が「{ }」の宣言</param>
    /// <param name="typeIndent">宣言の字下げ</param>
    /// <param name="newLine">改行</param>
    /// <returns>見出しの行に続く開き括弧を次の行へ移して開き括弧の後で改行する宣言</returns>
    private static TypeDeclarationSyntax WithOpenBraceLine(TypeDeclarationSyntax declaration, string typeIndent, string newLine)
    {
        var previous = declaration.OpenBraceToken.GetPreviousToken();
        if (!previous.TrailingTrivia.Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            declaration = declaration.ReplaceToken(previous, previous.WithTrailingTrivia(previous.TrailingTrivia.Where(trivia => !trivia.IsKind(SyntaxKind.WhitespaceTrivia))));
            declaration = declaration.WithOpenBraceToken(declaration.OpenBraceToken.WithLeadingTrivia(Indent(typeIndent).Insert(0, EndOfLine(newLine))));
        }

        return declaration.WithOpenBraceToken(declaration.OpenBraceToken.WithTrailingTrivia(EndOfLine(newLine)));
    }

    /// <summary>既存の member と足す member の間の改行</summary>
    /// <param name="members">既存の member</param>
    /// <param name="newLine">改行</param>
    /// <returns>member が無いときの空か最後の member の行を閉じて一行空ける改行</returns>
    private static string Separator(SyntaxList<MemberDeclarationSyntax> members, string newLine)
    {
        if (members.Count == 0)
            return "";

        return members[members.Count - 1].GetTrailingTrivia().Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)) ? newLine : newLine + newLine;
    }

    /// <summary>行から作る member の宣言</summary>
    private static MemberDeclarationSyntax Member(IReadOnlyList<SequenceEqualityLine> lines, string prefix, string newLine, string memberIndent, string unit)
    {
        var text = prefix + string.Concat(lines.Select(line => memberIndent + string.Concat(Enumerable.Repeat(unit, line.Depth)) + line.Text + newLine));
        return ParseMemberDeclaration(text)!.WithAdditionalAnnotations(Simplifier.Annotation);
    }

    /// <summary>最初の token の前の字下げ</summary>
    private static string Indentation(SyntaxTriviaList leading) =>
        leading.Count > 0 && leading[leading.Count - 1].IsKind(SyntaxKind.WhitespaceTrivia) ? leading[leading.Count - 1].ToFullString() : "";

    private static SyntaxTriviaList Indent(string indentation) => indentation.Length == 0 ? TriviaList() : TriviaList(Whitespace(indentation));
}
