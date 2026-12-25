using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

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
            || (
                section.Statements.Count > 1
                && !inner.Sections.SelectMany(innerSection => innerSection.Labels).Any(CatchesAll)
                && LaterSectionMayMatch(section, pattern, model, cancellationToken)
            )
            || Layer(section, pattern, inner, model, cancellationToken) is not { } layer
        )
            return null;

        return inner.Sections.Any(innerSection =>
            innerSection.Labels.Count > 1 && Uses(innerSection, layer.Variable, model)
        )
            ? null
            : layer;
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

    /// <summary>switch 文のラベルが全ての値に合うかの判定</summary>
    /// <param name="label">内側の switch 文のラベル</param>
    /// <returns>default か when の無い破棄の case なら true</returns>
    private static bool CatchesAll(SwitchLabelSyntax label) =>
        label
            is DefaultSwitchLabelSyntax
                or CasePatternSwitchLabelSyntax
                {
                    WhenClause: null,
                    Pattern: DiscardPatternSyntax
                        or VarPatternSyntax { Designation: DiscardDesignationSyntax }
                };

    /// <summary>外側の後の節が層の外側の case の値に合いうるかの判定</summary>
    /// <param name="section">層の節</param>
    /// <param name="pattern">外側の case を束縛する宣言の pattern</param>
    /// <param name="model">構文の semantic model</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>後の節に default・pattern でないラベル・絞る型へ case の型から変換できる pattern のどれかがあれば true</returns>
    private static bool LaterSectionMayMatch(
        SwitchSectionSyntax section,
        DeclarationPatternSyntax pattern,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            model.GetTypeInfo(pattern.Type, cancellationToken).Type is not { } matched
            || section.Parent is not SwitchStatementSyntax outer
        )
            return true;

        return outer
            .Sections.SkipWhile(other => other != section)
            .Skip(1)
            .SelectMany(other => other.Labels)
            .Any(label =>
                label is not CasePatternSwitchLabelSyntax later
                || model.GetOperation(later.Pattern, cancellationToken)
                    is not IPatternOperation operation
                || model
                    .Compilation.ClassifyCommonConversion(matched, operation.NarrowedType)
                    .Exists
            );
    }
}
