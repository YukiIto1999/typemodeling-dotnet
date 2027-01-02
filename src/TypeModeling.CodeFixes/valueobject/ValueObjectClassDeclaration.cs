using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.CodeFixes.Migration;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace TypeModeling.CodeFixes.ValueObject;

/// <summary>新しい Parse の宣言に書く名前</summary>
/// <param name="Result"><c>Result&lt;自身, 失敗&gt;</c> の型名</param>
/// <param name="Underlying">基底値の型名</param>
/// <param name="Self">自身の型名</param>
/// <param name="Validate">旧い Parse の新しい名前</param>
/// <param name="QualifiedMap">Map を拡張 method として呼べずに ResultMapping を修飾して呼ぶときの true</param>
internal sealed record ParseNames(
    string Result,
    string Underlying,
    string Self,
    string Validate,
    bool QualifiedMap
);

/// <summary>[ValueObject&lt;T&gt;] の record の宣言を [ValueObject] の sealed partial class の宣言にする構文の書き換え</summary>
internal static class ValueObjectClassDeclaration
{
    /// <summary>record の宣言と同じ member の class の宣言</summary>
    /// <param name="record">partial の record の宣言の一つ</param>
    /// <param name="attributes">非 generic の名前にする [ValueObject&lt;T&gt;] の属性</param>
    /// <param name="validate">旧い Parse の宣言
    /// この宣言に無いときの null</param>
    /// <param name="parse">旧い Parse の前に置く新しい Parse の宣言</param>
    /// <returns>属性・修飾子・member・trivia を保った class の宣言</returns>
    internal static ClassDeclarationSyntax Class(
        RecordDeclarationSyntax record,
        ICollection<SyntaxNode> attributes,
        MethodDeclarationSyntax? validate,
        MemberDeclarationSyntax parse
    )
    {
        var members = record.Members;
        if (validate is not null)
        {
            var (blank, rest) = MigrationSyntax.SplitBlankLines(validate.GetLeadingTrivia());
            var index = members.IndexOf(validate);
            members = members
                .Replace(
                    validate,
                    validate.WithLeadingTrivia(
                        TriviaList(EndOfLine(MigrationSyntax.EndOfLine(record))).AddRange(rest)
                    )
                )
                .Insert(index, parse.WithLeadingTrivia(blank.AddRange(parse.GetLeadingTrivia())));
        }

        var keyword = Token(
            record.Keyword.LeadingTrivia,
            SyntaxKind.ClassKeyword,
            record.ClassOrStructKeyword.IsKind(SyntaxKind.None)
                ? record.Keyword.TrailingTrivia
                : record.ClassOrStructKeyword.TrailingTrivia
        );
        var bodyless = record.OpenBraceToken.IsKind(SyntaxKind.None);
        var declaration = ClassDeclaration(
            List(
                record.AttributeLists.Select(list =>
                    list.ReplaceNodes(list.Attributes.Where(attributes.Contains), (_, attribute) =>
                        attribute.WithName(NonGeneric(attribute.Name))
                    )
                )
            ),
            record.Modifiers,
            keyword,
            record.Identifier,
            record.TypeParameterList,
            record.BaseList,
            record.ConstraintClauses,
            bodyless
                ? Token(TriviaList(Space), SyntaxKind.OpenBraceToken, TriviaList(Space))
                : record.OpenBraceToken,
            members,
            bodyless
                ? Token(
                    TriviaList(),
                    SyntaxKind.CloseBraceToken,
                    record.SemicolonToken.TrailingTrivia
                )
                : record.CloseBraceToken,
            bodyless ? default : record.SemicolonToken
        );
        return declaration;
    }

    /// <summary>旧い Parse の検証の結果を自身の型に包む新しい Parse の宣言</summary>
    /// <param name="names">宣言に書く名前</param>
    /// <param name="indent">member の字下げ</param>
    /// <param name="endOfLine">改行</param>
    /// <param name="documented">旧い Parse が文書化の comment を持つなら true</param>
    /// <returns>字下げと文書化の comment を前に改行を後に持つ宣言</returns>
    /// <remarks>引数の名前は生成した旧い Create と同じ raw
    /// 名前付きの引数で Create を呼ぶ呼び出しの Parse への書き換えでの通過</remarks>
    internal static MemberDeclarationSyntax Parse(
        ParseNames names,
        string indent,
        string endOfLine,
        bool documented
    )
    {
        var map = $"validated => new {names.Self}(validated)";
        var body = names.QualifiedMap
            ? $"global::TypeModeling.Domain.ResultMapping.Map({names.Validate}(raw), {map})"
            : $"{names.Validate}(raw).Map({map})";
        var documentation = documented
            ? $"{indent}/// <summary>外部表現の検証を経た値オブジェクトの構築</summary>{endOfLine}"
                + $"{indent}/// <param name=\"raw\">検証していない外部表現</param>{endOfLine}"
                + $"{indent}/// <returns>検証に成功した値オブジェクトまたは検証の理由を持つ失敗</returns>{endOfLine}"
            : "";
        return ParseMemberDeclaration(
            $"{documentation}{indent}public static {names.Result} Parse({names.Underlying} raw) => {body};{endOfLine}"
        )!;
    }

    /// <summary>型引数を除いた属性の名前</summary>
    /// <param name="name">[ValueObject&lt;T&gt;] の属性の名前</param>
    /// <returns>修飾と trivia を保った型引数の無い名前</returns>
    private static NameSyntax NonGeneric(NameSyntax name) =>
        name switch
        {
            GenericNameSyntax generic => IdentifierName(generic.Identifier).WithTriviaFrom(generic),
            QualifiedNameSyntax { Right: GenericNameSyntax generic } qualified =>
                qualified.WithRight(IdentifierName(generic.Identifier).WithTriviaFrom(generic)),
            AliasQualifiedNameSyntax { Name: GenericNameSyntax generic } alias => alias.WithName(
                IdentifierName(generic.Identifier).WithTriviaFrom(generic)
            ),
            _ => name,
        };
}
