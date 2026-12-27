using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>switch 文の節の層の判定</summary>
public static partial class LayeredUnionMatching
{
    /// <summary>switch 文の層の節</summary>
    /// <param name="section">外側の節</param>
    /// <param name="subject">外側の照合の対象</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>層なら層
    /// それ以外は null</returns>
    private static LayeredUnionMatch? Section(
        SwitchSectionSyntax section,
        UnionValueSubject subject,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            section.Labels.Count != 1
            || section.Labels[0] is not CasePatternSwitchLabelSyntax { WhenClause: null } label
            || Declaration(label.Pattern, subject) is not { } pattern
            || OnlySwitch(section) is not { Sections.Count: > 0 } inner
            || UnionValueMatching.HasGoto(inner)
        )
            return null;

        return Layer(section, pattern, inner, model, cancellationToken);
    }

    /// <summary>節の唯一の処理である switch 文</summary>
    /// <param name="section">外側の節</param>
    /// <returns>節の文が switch 文と break か全ての節が抜けるときの switch 文だけならその switch 文
    /// それ以外は null</returns>
    private static SwitchStatementSyntax? OnlySwitch(SwitchSectionSyntax section) =>
        section.Statements.Count == 1
        || (section.Statements.Count == 2 && section.Statements[1] is BreakStatementSyntax)
            ? section.Statements[0] as SwitchStatementSyntax
            : null;
}
