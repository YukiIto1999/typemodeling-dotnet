using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.CodeFixes.Migration;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>[Equatable] の class の宣言を位置引数の sealed record にする書き換えのうち書き換える前の構文木から決めた部分</summary>
/// <param name="Removed">消す property とコンストラクタの member の並びの位置</param>
/// <param name="Equatable">外す [Equatable] の属性の並びの位置と並びの中の位置</param>
/// <param name="KeepPartial">[Comparable] の生成のために partial を残すなら true</param>
/// <param name="Parameters">位置引数の並び</param>
/// <param name="Documentation">型の文書化の comment に足す位置引数の名前と説明</param>
internal sealed record EquatableRecordParts(
    ImmutableArray<int> Removed,
    ImmutableArray<(int List, int Attribute)> Equatable,
    bool KeepPartial,
    ParameterListSyntax Parameters,
    ImmutableArray<(string Name, string Text)> Documentation
)
{
    /// <summary>class の宣言と同じ属性・修飾子・他の member の record の宣言</summary>
    /// <param name="declaration">member の中の利用を書き換えた class の宣言
    /// member の数と順は書き換える前と同じ</param>
    /// <returns>[Equatable] と property とコンストラクタを除いて位置引数を持つ record の宣言</returns>
    internal RecordDeclarationSyntax Record(ClassDeclarationSyntax declaration)
    {
        var endOfLine = MigrationSyntax.EndOfLine(declaration);
        var leading = declaration.GetLeadingTrivia();
        var lists = AttributeLists(declaration);
        var modifiers = TokenList(
            declaration.Modifiers.Where(modifier =>
                KeepPartial || !modifier.IsKind(SyntaxKind.PartialKeyword)
            )
        );
        var members = Members(declaration);
        var named = declaration.TypeParameterList is { } typeParameters
            ? typeParameters.GreaterThanToken
            : declaration.Identifier;
        var bodyless = members.Count == 0;
        var record = RecordDeclaration(
            SyntaxKind.RecordDeclaration,
            lists,
            modifiers,
            Token(
                declaration.Keyword.LeadingTrivia,
                SyntaxKind.RecordKeyword,
                declaration.Keyword.TrailingTrivia
            ),
            default,
            declaration.Identifier,
            declaration.TypeParameterList,
            Parameters.WithCloseParenToken(
                Parameters.CloseParenToken.WithTrailingTrivia(named.TrailingTrivia)
            ),
            declaration.BaseList,
            declaration.ConstraintClauses,
            bodyless ? default : declaration.OpenBraceToken,
            members,
            bodyless ? default : declaration.CloseBraceToken,
            bodyless
                ? Token(
                    TriviaList(),
                    SyntaxKind.SemicolonToken,
                    declaration.CloseBraceToken.TrailingTrivia
                )
                : default
        );
        record = record.ReplaceToken(
            record.TypeParameterList?.GreaterThanToken ?? record.Identifier,
            named.WithTrailingTrivia()
        );
        if (bodyless)
            record = record.ReplaceToken(
                record.SemicolonToken.GetPreviousToken(),
                record.SemicolonToken.GetPreviousToken().WithTrailingTrivia()
            );

        return record.WithLeadingTrivia(Documented(leading, endOfLine));
    }

    /// <summary>[Equatable] を外した属性の並び</summary>
    /// <param name="declaration">class の宣言</param>
    /// <returns>[Equatable] だけを持つ並びを除いた属性の並び</returns>
    private SyntaxList<AttributeListSyntax> AttributeLists(ClassDeclarationSyntax declaration) =>
        List(
            declaration
                .AttributeLists.Select(
                    (list, index) =>
                        list.WithAttributes(
                            SeparatedList(
                                list.Attributes.Where(
                                    (_, attribute) => !Equatable.Contains((index, attribute))
                                )
                            )
                        )
                )
                .Where(list => list.Attributes.Count > 0)
        );

    /// <summary>property とコンストラクタを除いた member</summary>
    /// <param name="declaration">class の宣言</param>
    /// <returns>最初の member の前の空行を除いた残りの member</returns>
    private SyntaxList<MemberDeclarationSyntax> Members(ClassDeclarationSyntax declaration)
    {
        var members = List(declaration.Members.Where((_, index) => !Removed.Contains(index)));
        if (members.Count > 0)
            members = members.Replace(
                members[0],
                members[0]
                    .WithLeadingTrivia(
                        MigrationSyntax.SplitBlankLines(members[0].GetLeadingTrivia()).Remainder
                    )
            );

        return members;
    }

    /// <summary>型の文書化の comment への位置引数の説明の追加</summary>
    /// <param name="leading">型の宣言の前の trivia</param>
    /// <param name="endOfLine">改行</param>
    /// <returns>文書化の comment の後か comment が無いときの宣言の直前に param の要素を足した trivia</returns>
    private SyntaxTriviaList Documented(SyntaxTriviaList leading, string endOfLine)
    {
        if (Documentation.IsEmpty)
            return leading;

        var indent = Whitespace(MigrationSyntax.Indent(leading));
        var comment = leading.LastOrDefault(trivia =>
            trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
        );
        var lines = Documentation
            .Select(entry =>
                ParseLeadingTrivia(
                    $"/// <param name=\"{entry.Name}\">{entry.Text}</param>{endOfLine}"
                )
            )
            .ToArray();
        return comment.IsKind(SyntaxKind.None)
            ? leading.AddRange(lines.SelectMany(line => line.Add(indent)))
            : leading.InsertRange(
                leading.IndexOf(comment) + 1,
                lines.SelectMany(line => line.Insert(0, indent))
            );
    }
}
