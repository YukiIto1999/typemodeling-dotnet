using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.CodeFixes.Union;

/// <summary>[Union] の partial struct の宣言を union の宣言にする text の変更</summary>
/// <remarks>
/// 対応の下限の Roslyn 4.14 が union 宣言の構文を持たないための構文木でなく text の変更
/// 文書の言語の版(C# 15)での再構文解析
/// </remarks>
internal static class UnionDeclarationEdits
{
    /// <summary>case 型の書き方が宣言の頭で別の型を指すときの nullable の注釈を保つ短い書式</summary>
    private static readonly SymbolDisplayFormat CaseTypeFormat =
        SymbolDisplayFormat.MinimallyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
        );

    /// <summary>case 型の並び</summary>
    /// <param name="cases">全ての partial の宣言の Case の宣言(case 型の順)</param>
    /// <param name="declaration">case 型の並びを置く partial の宣言</param>
    /// <param name="models">文書の tree ごとの semantic model</param>
    /// <returns>括弧で囲んだ case 型の並び</returns>
    internal static string CaseList(
        ImmutableArray<MethodDeclarationSyntax> cases,
        TypeDeclarationSyntax declaration,
        IReadOnlyDictionary<SyntaxTree, SemanticModel> models
    ) =>
        "("
        + string.Join(
            ", ",
            cases.Select(method =>
                CaseType(
                    method,
                    models[method.SyntaxTree],
                    declaration,
                    models[declaration.SyntaxTree]
                )
            )
        )
        + ")";

    /// <summary>一つの partial の宣言の変更</summary>
    /// <param name="declaration">partial struct の宣言</param>
    /// <param name="cases">宣言が持つ Case の宣言</param>
    /// <param name="caseList">宣言に置く case 型の並び
    /// 他の partial の宣言に置くときの null</param>
    /// <param name="model">宣言の文書の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>[Union] を外して struct を union にして Case の宣言を消して case 型の並びを置く変更</returns>
    internal static IEnumerable<TextChange> Changes(
        TypeDeclarationSyntax declaration,
        ImmutableArray<MethodDeclarationSyntax> cases,
        string? caseList,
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
        var keyword = new TextChange(declaration.Keyword.Span, "union");
        return unionAttributes.Append(keyword).Concat(CaseChanges(declaration, cases, caseList));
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
            list.GetTrailingTrivia().All(IsLayout) && next.LeadingTrivia.All(IsLayout)
                ? next.Span.Start
                : list.Span.End;
        return new TextChange(TextSpan.FromBounds(list.Span.Start, end), string.Empty);
    }

    /// <summary>Case の宣言を消して名前の後に case 型の並びを置く変更</summary>
    /// <param name="declaration">partial の宣言</param>
    /// <param name="cases">宣言が持つ Case の宣言</param>
    /// <param name="caseList">宣言に置く case 型の並び
    /// 他の partial の宣言に置くときの null</param>
    /// <returns>case 型の並びの挿入・Case の宣言の削除・並びを置く宣言の本体が空になるときの本体の ; への置換の変更</returns>
    /// <remarks>並びを置かない宣言での本体が空になっても保つ波括弧</remarks>
    private static IEnumerable<TextChange> CaseChanges(
        TypeDeclarationSyntax declaration,
        ImmutableArray<MethodDeclarationSyntax> cases,
        string? caseList
    )
    {
        var at = declaration.TypeParameterList?.Span.End ?? declaration.Identifier.Span.End;
        var kept = declaration
            .Members.Where(member => !cases.Any(method => method.Span == member.Span))
            .ToArray();
        if (caseList is not null && kept.Length == 0 && !KeepsBody(declaration, cases))
            return BodyRemoval(declaration, at, caseList);

        var removals = cases.Select(method => new TextChange(
            TextSpan.FromBounds(RemovalStart(method), method.FullSpan.End),
            string.Empty
        ));
        var insertion = caseList is null
            ? []
            : new[] { new TextChange(new TextSpan(at, 0), caseList) };
        return insertion
            .Concat(removals)
            .Concat(cases.IsEmpty ? [] : LeadingBlankLines(declaration, kept));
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
            .All(IsLayout)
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
            .TakeWhile(IsLayout)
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

    /// <summary>case 型の並びに書く型</summary>
    /// <param name="method">Case の宣言</param>
    /// <param name="methodModel">Case の宣言の文書の semantic model</param>
    /// <param name="declaration">case 型の並びを置く partial の宣言</param>
    /// <param name="model">並びを置く宣言の文書の semantic model</param>
    /// <returns>Case の引数の型の書き方
    /// 並びを置く宣言の頭(型の member が見えない)で別の型を指すときのそこで指せる書き方</returns>
    private static string CaseType(
        MethodDeclarationSyntax method,
        SemanticModel methodModel,
        TypeDeclarationSyntax declaration,
        SemanticModel model
    )
    {
        var syntax = method.ParameterList.Parameters[0].Type!;
        var type = methodModel.GetTypeInfo(syntax).Type;
        var position = declaration.Identifier.SpanStart;
        var bound = model
            .GetSpeculativeTypeInfo(
                position,
                syntax,
                SpeculativeBindingOption.BindAsTypeOrNamespace
            )
            .Type;
        return type is null || SymbolEqualityComparer.Default.Equals(type, bound)
            ? syntax.ToString()
            : type.ToMinimalDisplayString(model, position, CaseTypeFormat);
    }

    /// <summary>空白か改行の trivia かの判定</summary>
    /// <param name="trivia">判定する trivia</param>
    /// <returns>空白か改行なら true</returns>
    private static bool IsLayout(SyntaxTrivia trivia) =>
        trivia.IsKind(SyntaxKind.WhitespaceTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia);
}
