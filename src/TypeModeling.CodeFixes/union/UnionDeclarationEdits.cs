using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.Analyzers.Facts;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>[Union] の partial struct の宣言を union の宣言にする text の変更</summary>
/// <remarks>
/// 対応の下限の Roslyn 4.14 が union 宣言の構文を持たないための構文木でなく text の変更
/// 文書の言語の版(C# 15)での再構文解析
/// </remarks>
internal static class UnionDeclarationEdits
{
    /// <summary>一つの partial の宣言の変更</summary>
    /// <param name="declaration">partial struct の宣言</param>
    /// <param name="cases">宣言が持つ Case の宣言</param>
    /// <param name="body">宣言に足す case 型の並びと member
    /// 他の partial の宣言に足すときの null</param>
    /// <param name="keepsPartial">partial を残すか</param>
    /// <param name="model">宣言の文書の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>[Union] と要らない partial を外して struct を union にして Case の宣言を消して case 型の並びを置く変更</returns>
    internal static IEnumerable<TextChange> Changes(
        TypeDeclarationSyntax declaration,
        ImmutableArray<MethodDeclarationSyntax> cases,
        UnionBody? body,
        bool keepsPartial,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var unionAttributes = declaration
            .AttributeLists.SelectMany(list => list.Attributes)
            .Where(attribute =>
                model
                    .GetSymbolInfo(attribute, cancellationToken)
                    .Symbol?.ContainingType?.ToDisplayString()
                == UnionTypeSet.UnionAttributeMetadataName
            )
            .Select(AttributeRemoval);
        var partials = declaration
            .Modifiers.Where(modifier =>
                !keepsPartial && modifier.IsKind(SyntaxKind.PartialKeyword)
            )
            .Select(modifier => new TextChange(
                TextSpan.FromBounds(modifier.SpanStart, modifier.FullSpan.End),
                string.Empty
            ));
        var keyword = new TextChange(declaration.Keyword.Span, "union");
        return unionAttributes
            .Concat(partials)
            .Append(keyword)
            .Concat(CaseChanges(declaration, cases, body));
    }

    /// <summary>[Union] の属性を消す変更</summary>
    /// <param name="attribute">[Union] の属性</param>
    /// <returns>他の属性と並ぶときの区切りごとか一つだけの属性の並びのときの並びと空白だけが続く行の残りを消す変更</returns>
    private static TextChange AttributeRemoval(AttributeSyntax attribute)
    {
        var list = (AttributeListSyntax)attribute.Parent!;
        var attributes = list.Attributes;
        if (attributes.Count > 1)
        {
            var index = attributes.IndexOf(attribute);
            var span =
                index == 0
                    ? TextSpan.FromBounds(attribute.Span.Start, attributes[1].Span.Start)
                    : TextSpan.FromBounds(
                        attributes.GetSeparator(index - 1).Span.Start,
                        attribute.Span.End
                    );
            return new TextChange(span, string.Empty);
        }

        var next = list.GetLastToken().GetNextToken();
        var end =
            list.GetTrailingTrivia().All(MigrationSyntax.IsLayout)
            && next.LeadingTrivia.All(MigrationSyntax.IsLayout)
                ? next.Span.Start
                : list.Span.End;
        return new TextChange(TextSpan.FromBounds(list.Span.Start, end), string.Empty);
    }

    /// <summary>Case の宣言を消して名前の後に case 型の並びを置く変更</summary>
    /// <param name="declaration">partial の宣言</param>
    /// <param name="cases">宣言が持つ Case の宣言</param>
    /// <param name="body">宣言に足す case 型の並びと member
    /// 他の partial の宣言に足すときの null</param>
    /// <returns>case 型の並びと member の挿入・Case の宣言の削除・並びを置く宣言の本体が空になるときの本体の ; への置換の変更</returns>
    /// <remarks>並びを置かない宣言での本体が空になっても保つ波括弧</remarks>
    private static IEnumerable<TextChange> CaseChanges(
        TypeDeclarationSyntax declaration,
        ImmutableArray<MethodDeclarationSyntax> cases,
        UnionBody? body
    )
    {
        var at = declaration.TypeParameterList?.Span.End ?? declaration.Identifier.Span.End;
        var kept = declaration
            .Members.Where(member => !cases.Any(method => method.Span == member.Span))
            .ToArray();
        if (body is { Members: "" } && kept.Length == 0 && !KeepsBody(declaration, cases))
            return BodyRemoval(declaration, at, body.CaseList);

        var removals = cases.Select(method => new TextChange(
            TextSpan.FromBounds(RemovalStart(method), method.FullSpan.End),
            string.Empty
        ));
        return (body is null ? [] : Insertions(body, declaration, kept, at))
            .Concat(removals)
            .Concat(cases.IsEmpty ? [] : LeadingBlankLines(declaration, kept));
    }

    /// <summary>case 型の並びを名前の後に置いて member を本体の終わりに足す変更</summary>
    /// <param name="body">宣言に足す text</param>
    /// <param name="declaration">case 型の並びを置く宣言</param>
    /// <param name="kept">Case の宣言を除いた残る member</param>
    /// <param name="at">case 型の並びを置く位置</param>
    /// <returns>並びの挿入と member があるときのその挿入</returns>
    private static IEnumerable<TextChange> Insertions(
        UnionBody body,
        TypeDeclarationSyntax declaration,
        MemberDeclarationSyntax[] kept,
        int at
    )
    {
        yield return new TextChange(new TextSpan(at, 0), body.CaseList);
        if (body.Members.Length == 0)
            yield break;

        yield return kept.Length == 0
            ? new TextChange(new TextSpan(declaration.OpenBraceToken.FullSpan.End, 0), body.Members)
            : new TextChange(
                new TextSpan(kept[kept.Length - 1].FullSpan.End, 0),
                MigrationSyntax.EndOfLine(declaration) + body.Members
            );
    }

    /// <summary>空になった本体を ; にする変更</summary>
    /// <param name="declaration">Case の宣言を持つ partial の宣言</param>
    /// <param name="at">case 型の並びを置く位置</param>
    /// <param name="caseList">case 型の並び</param>
    /// <returns>宣言の頭の後から本体の終わり(後に ; があればそれ)までを ; にして case 型の並びを置く変更</returns>
    private static IEnumerable<TextChange> BodyRemoval(
        TypeDeclarationSyntax declaration,
        int at,
        string caseList
    )
    {
        var head = declaration.OpenBraceToken.GetPreviousToken().Span.End;
        var end = (
            declaration.SemicolonToken.IsKind(SyntaxKind.None)
                ? declaration.CloseBraceToken
                : declaration.SemicolonToken
        )
            .Span
            .End;
        return head == at
            ? [new TextChange(TextSpan.FromBounds(at, end), caseList + ";")]
            :
            [
                new TextChange(new TextSpan(at, 0), caseList),
                new TextChange(TextSpan.FromBounds(head, end), ";"),
            ];
    }

    /// <summary>member が残らない本体を消さずに保つかの判定</summary>
    /// <param name="declaration">Case の宣言を持つ partial の宣言</param>
    /// <param name="cases">Case の宣言</param>
    /// <returns>本体の波括弧の内側に comment か Case の宣言の前に preprocessor の指示があるときの true</returns>
    private static bool KeepsBody(
        TypeDeclarationSyntax declaration,
        ImmutableArray<MethodDeclarationSyntax> cases
    ) =>
        !declaration
            .OpenBraceToken.TrailingTrivia.Concat(declaration.CloseBraceToken.LeadingTrivia)
            .All(MigrationSyntax.IsLayout)
        || cases.Any(method => method.GetLeadingTrivia().Any(trivia => trivia.IsDirective));

    /// <summary>Case の宣言を消す範囲の始まり</summary>
    /// <param name="method">Case の宣言</param>
    /// <returns>前の trivia(文書化の comment と空行)の始まり
    /// preprocessor の指示があるときの最後の指示の後</returns>
    private static int RemovalStart(MethodDeclarationSyntax method) =>
        method.GetLeadingTrivia().LastOrDefault(trivia => trivia.IsDirective)
            is { RawKind: not 0 } directive
            ? directive.FullSpan.End
            : method.FullSpan.Start;

    /// <summary>消した Case の宣言の後に本体の先頭に来る member の前の空行を消す変更</summary>
    /// <param name="declaration">Case の宣言を持つ partial の宣言</param>
    /// <param name="kept">残る member</param>
    /// <returns>先頭の Case の宣言を消して残る最初の member が本体の先頭になるときのその前の空行を消す変更</returns>
    private static IEnumerable<TextChange> LeadingBlankLines(
        TypeDeclarationSyntax declaration,
        MemberDeclarationSyntax[] kept
    )
    {
        if (kept.Length == 0 || declaration.Members.IndexOf(kept[0]) == 0)
            return [];

        var blank = kept[0]
            .GetLeadingTrivia()
            .TakeWhile(MigrationSyntax.IsLayout)
            .Where(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            .ToArray();
        return blank.Length == 0
            ? []
            :
            [
                new TextChange(
                    TextSpan.FromBounds(
                        kept[0].FullSpan.Start,
                        blank[blank.Length - 1].FullSpan.End
                    ),
                    string.Empty
                ),
            ];
    }
}
