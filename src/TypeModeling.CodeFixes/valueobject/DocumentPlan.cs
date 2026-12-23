using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.CodeFixes.Migration;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace TypeModeling.CodeFixes.ValueObject;

/// <summary>一つの文書での [ValueObject&lt;T&gt;] の record から class への書き換えの計画</summary>
/// <remarks>書き換える前の構文木の位置
/// 名前と with 式の先の書き換えとその後の record の宣言の class への書き換え</remarks>
internal sealed class DocumentPlan
{
    /// <summary>名前を書き換える識別子の開始位置と新しい名前</summary>
    internal Dictionary<int, string> Renames { get; } = [];

    /// <summary>class にする record の宣言の範囲</summary>
    internal List<TextSpan> Declarations { get; } = [];

    /// <summary>名前から型引数を除く [ValueObject&lt;T&gt;] の属性の範囲</summary>
    internal HashSet<TextSpan> Attributes { get; } = [];

    /// <summary>受け手だけにする書き込む member の無い with 式の範囲</summary>
    internal List<TextSpan> Copies { get; } = [];

    /// <summary>旧い Parse の宣言の範囲とその前に置く新しい Parse の宣言
    /// この文書に無いときの null</summary>
    internal (TextSpan Validate, MemberDeclarationSyntax Parse)? Parse { get; set; }

    /// <summary>計画の適用</summary>
    /// <param name="root">書き換える前の構文木の根</param>
    /// <returns>書き換えた構文木の根</returns>
    internal SyntaxNode Apply(SyntaxNode root)
    {
        var declarations = Declarations
            .Select(span => (SyntaxNode)MigrationSyntax.Find<RecordDeclarationSyntax>(root, span))
            .ToList();
        var attributes = Attributes
            .Select(span => (SyntaxNode)MigrationSyntax.Find<AttributeSyntax>(root, span))
            .ToList();
        var validate = Parse is { } parse
            ? MigrationSyntax.Find<MethodDeclarationSyntax>(root, parse.Validate)
            : null;
        var tracked = declarations.Concat(attributes);
        if (validate is not null)
            tracked = tracked.Append(validate);

        // 追跡の印が位置を変えないための追跡した構文木での範囲からの with 式と識別子の探索
        root = root.TrackNodes(tracked);
        var copies = Copies
            .Select(span => MigrationSyntax.Find<WithExpressionSyntax>(root, span))
            .Where(copy => copy.Initializer.Expressions.Count == 0)
            .ToArray();
        var tokens = Renames
            .Keys.Select(position => root.FindToken(position))
            .Where(token => Renames.ContainsKey(token.SpanStart))
            .ToArray();
        root = root.ReplaceSyntax(
            copies,
            (_, rewritten) =>
                ((WithExpressionSyntax)rewritten).Expression.WithTriviaFrom(rewritten),
            tokens,
            (original, _) =>
                Identifier(
                    original.LeadingTrivia,
                    Renames[original.SpanStart],
                    original.TrailingTrivia
                ),
            [],
            (trivia, _) => trivia
        );

        foreach (var declaration in declarations)
        {
            var record = root.GetCurrentNode((RecordDeclarationSyntax)declaration)!;
            var current = attributes
                .Select(attribute => root.GetCurrentNode(attribute))
                .Where(attribute => attribute is not null)
                .ToList();
            var method = validate is null ? null : root.GetCurrentNode(validate);
            var migrated = ValueObjectClassDeclaration.Class(
                record,
                current!,
                method is not null && record.Members.Contains(method) ? method : null,
                Parse?.Parse ?? null!
            );
            root = root.ReplaceNode(record, migrated);
        }

        return root;
    }
}
