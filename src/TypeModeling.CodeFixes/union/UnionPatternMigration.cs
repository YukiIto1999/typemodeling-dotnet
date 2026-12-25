using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>union の Value に当てた pattern を同じ値に当たる C# 15 の union への pattern に移す規則</summary>
/// <remarks>
/// case の値にそのまま当たる pattern はそのまま
/// 他の pattern は <c>{ Value: P }</c> に包んだ Value への当て
/// 判定の対象は元の tree の構文だけ
/// </remarks>
internal sealed class UnionPatternMigration
{
    /// <summary>union の case 型に照らす判定</summary>
    private readonly UnionCasePatterns patterns;

    /// <summary>元の pattern が既に union への pattern なら true</summary>
    private readonly bool migrated;

    /// <summary>union の pattern の移し方</summary>
    /// <param name="model">元の tree の semantic model</param>
    /// <param name="subject">照合の対象</param>
    internal UnionPatternMigration(SemanticModel model, UnionValueSubject subject)
    {
        patterns = new UnionCasePatterns(model, subject.Union);
        migrated = subject.MatchesUnion;
    }

    /// <summary>Value に当てた pattern と同じ値に当たる union への pattern</summary>
    /// <param name="pattern">元の tree の pattern</param>
    /// <returns>捨てる pattern と case の値に当たる pattern でのそのものか他の <c>{ Value: P }</c></returns>
    internal PatternSyntax Rewrite(PatternSyntax pattern) =>
        migrated || pattern is DiscardPatternSyntax || patterns.Keeps(pattern)
            ? pattern
            : UnionPatternSyntax.Wrap(pattern);

    /// <summary>switch 文の case の定数か型のラベルの値と同じ値に当たる union への pattern</summary>
    /// <param name="value">元の tree の <c>case X:</c> の X</param>
    /// <returns>case の値に当たるときの X の定数の pattern か他の <c>{ Value: X }</c></returns>
    internal PatternSyntax Rewrite(ExpressionSyntax value) =>
        migrated || patterns.KeepsConstant(value)
            ? SyntaxFactory.ConstantPattern(value)
            : UnionPatternSyntax.Wrap(SyntaxFactory.ConstantPattern(value));

    /// <summary>Value に当てた switch 文のラベルと同じ値に当たる union へのラベル</summary>
    /// <param name="label">元の tree のラベル</param>
    /// <returns>書き換えたラベル
    /// default はそのもの</returns>
    internal SwitchLabelSyntax Rewrite(SwitchLabelSyntax label) =>
        label switch
        {
            CasePatternSwitchLabelSyntax casePattern => casePattern.WithPattern(
                Rewrite(casePattern.Pattern)
            ),
            CaseSwitchLabelSyntax caseLabel
                when !migrated && !patterns.KeepsConstant(caseLabel.Value) =>
                SyntaxFactory.CasePatternSwitchLabel(
                    caseLabel.Keyword,
                    UnionPatternSyntax.Wrap(SyntaxFactory.ConstantPattern(caseLabel.Value)),
                    whenClause: null,
                    caseLabel.ColonToken
                ),
            _ => label,
        };

    /// <summary>型がどれかの case 型と pattern で互換かの判定</summary>
    /// <param name="type">元の tree の型</param>
    /// <returns>互換なら true</returns>
    internal bool Compatible(TypeSyntax type) => patterns.Compatible(type);
}
