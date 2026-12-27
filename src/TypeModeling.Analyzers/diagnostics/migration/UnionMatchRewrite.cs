using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>union の Value への照合の C# 15 の union への照合への書き換え</summary>
/// <remarks>
/// code fix の書く構文と analyzer が compiler に判定させる構文の共通の作り方
/// case の値に当たる型を確かめる pattern はそのまま
/// 他の pattern は <c>{ Value: P }</c> に包んだ同じ値への当て
/// </remarks>
public static partial class UnionMatchRewrite
{
    /// <summary>書き換えが作った整形の要る構文の印</summary>
    public static SyntaxAnnotation Unformatted { get; } = new("TypeModeling.Unformatted");

    /// <summary>Value への照合と同じ値に当たる union への照合</summary>
    /// <param name="matching">元の tree の照合の構文</param>
    /// <param name="match">照合する Value と union</param>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>.Value を外して pattern を移した照合</returns>
    public static SyntaxNode Of(
        SyntaxNode matching,
        UnionValueMatch match,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!match.Direct)
            return OfTuple(matching, match, model);

        var migration = new UnionPatternMigration(model, match.Subjects[0]);
        var governing = UnionPatternSyntax.WithoutValue(match.Subjects[0]);
        return matching switch
        {
            SwitchExpressionSyntax switchExpression => switchExpression
                .WithArms(
                    SyntaxFactory.SeparatedList(
                        switchExpression.Arms.Select(arm =>
                            arm.WithPattern(migration.Rewrite(arm.Pattern))
                        ),
                        switchExpression.Arms.GetSeparators()
                    )
                )
                .WithGoverningExpression(governing),
            SwitchStatementSyntax switchStatement => switchStatement
                .WithSections(
                    SyntaxFactory.List(
                        switchStatement.Sections.Select(section =>
                            section.WithLabels(
                                SyntaxFactory.List(section.Labels.Select(migration.Rewrite))
                            )
                        )
                    )
                )
                .WithExpression(governing),
            IsPatternExpressionSyntax isPattern => isPattern
                .WithPattern(migration.Rewrite(isPattern.Pattern))
                .WithExpression(governing),
            BinaryExpressionSyntax isType => isType.WithLeft(governing),
            _ => matching,
        };
    }

    /// <summary>層を展開した union への照合</summary>
    /// <param name="matching">元の tree の外側の switch 式か switch 文</param>
    /// <param name="match">外側の照合の対象と層</param>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>.Value を外して層を展開した照合
    /// 層から作った arm と節に付いた層の印</returns>
    public static SyntaxNode Of(
        SyntaxNode matching,
        LayeredUnionMatches match,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        var expansion = new NestedUnionExpansion(
            new UnionPatternMigration(model, match.Subject),
            match.Layers.ToDictionary(layer => layer.Outer),
            model,
            cancellationToken
        );
        var governing = UnionPatternSyntax.WithoutValue(match.Subject);
        return matching switch
        {
            SwitchExpressionSyntax switchExpression => expansion
                .Arms(switchExpression)
                .WithGoverningExpression(governing),
            SwitchStatementSyntax switchStatement => expansion
                .Sections(switchStatement)
                .WithExpression(governing),
            _ => matching,
        };
    }
}
