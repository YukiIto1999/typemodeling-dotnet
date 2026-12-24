using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Exhaustiveness;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.CodeFixes.Exhaustiveness;

/// <summary>switch 文の case のラベルが扱わない入力の位置の case 型と enum の member</summary>
/// <remarks>
/// 入力そのものの位置の葉(union の case 型・閉じた class の直接の派生・閉じた enum の member)だけの列挙
/// 入れ子の位置の葉の除外
/// 葉ごとの arm をラベルの arm の後に置いた switch 式の compiler による判定と到達できない(CS8510)葉の除外
/// </remarks>
internal static class MissingCases
{
    /// <summary>ラベルが扱いきらない葉</summary>
    /// <param name="statement">default 節が throw だけの switch 文</param>
    /// <param name="model">switch 文を含む tree の semantic model</param>
    /// <param name="cancellationToken">書き換えの cancellation token</param>
    /// <returns>ラベルの後に置いても到達できて compile できる葉
    /// 宣言の順</returns>
    internal static ImmutableArray<MissingCase> Of(
        SwitchStatementSyntax statement,
        SemanticModel model,
        CancellationToken cancellationToken
    )
    {
        if (
            model.GetOperation(statement, cancellationToken)
            is not ISwitchOperation { Value: var value }
        )
            return [];

        var leaves = Leaves(value, new TypeText(model, statement.SpanStart), model.Compilation);
        if (leaves.IsEmpty)
            return [];

        var plans = new Dictionary<SwitchStatementSyntax, FillerPlan>
        {
            [statement] = new FillerPlan([], [.. leaves.Select(leaf => leaf.Pattern)]),
        };
        var outcome = StatementProbe.Run(
            new ProbeCompilation(model.Compilation),
            model.SyntaxTree,
            plans,
            cancellationToken
        )[statement];
        var labelCount = StatementProbe.Labels(statement).Count();
        return [.. leaves.Where((_, index) => IsReachable(outcome, labelCount + index))];
    }

    /// <summary>入力の位置の葉</summary>
    /// <param name="value">switch 文の入力</param>
    /// <param name="typeText">派生の参照の可否を判定する switch の位置の文脈</param>
    /// <param name="compilation">派生を探す compilation</param>
    /// <returns>値を持つ case 型か派生の型の pattern か閉じた enum での名前付きの member の定数
    /// 入力が閉じた型でも union でもないときの空</returns>
    private static ImmutableArray<MissingCase> Leaves(
        IOperation value,
        TypeText typeText,
        Compilation compilation
    )
    {
        var unionMatching = CSharp15.HasUnions(value.Syntax.SyntaxTree);
        if (
            (
                PositionCollector.UnionOfValue(value)
                ?? PositionCollector.MatchedUnion(value.Type, unionMatching)
            ) is
            { } union
        )
            return Types(UnionTypeSet.CaseTypes(union));

        if (ClosedTypeSet.EffectiveClosedType(value.Type) is not { } closedType)
            return [];

        if (closedType.TypeKind != TypeKind.Enum)
            return Types(
                FillerPatterns
                    .PossibleSubtypes(closedType, typeText, compilation)
                    .OrderBy(
                        subtype =>
                            subtype
                                .Locations.FirstOrDefault(location => location.IsInSource)
                                ?.SourceTree?.FilePath,
                        System.StringComparer.Ordinal
                    )
                    .ThenBy(subtype =>
                        subtype
                            .Locations.FirstOrDefault(location => location.IsInSource)
                            ?.SourceSpan.Start
                        ?? int.MaxValue
                    )
            );

        var typeName = TypeText.Render(closedType);
        return
        [
            .. closedType
                .GetMembers()
                .OfType<IFieldSymbol>()
                .Where(field => field.HasConstantValue)
                .Select(field => new MissingCase(
                    typeName + "." + Identifier(field.Name),
                    IsConstant: true
                )),
        ];
    }

    /// <summary>値を持つ型ごとの型の葉</summary>
    /// <param name="types">case 型か派生の型</param>
    /// <returns>重なりを除いた型の pattern の葉
    /// 値を持たない型の除外
    /// 理由: 扱わなくても網羅であること</returns>
    private static ImmutableArray<MissingCase> Types(IEnumerable<ITypeSymbol> types) =>
        [
            .. types
                .Where(type => !Uninhabited.Is(type))
                .Select(type => new MissingCase(TypeText.Render(type), IsConstant: false))
                .Distinct(),
        ];

    /// <summary>member の名前を識別子に書いた文字列</summary>
    /// <param name="name">member の名前</param>
    /// <returns>keyword と同じ名前なら @ を付けた名前</returns>
    private static string Identifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

    /// <summary>試験の switch 式で足した arm への到達と compile の可否の判定</summary>
    /// <param name="outcome">試験の switch 式の診断</param>
    /// <param name="armIndex">足した arm の位置</param>
    /// <returns>到達できて arm の中にエラーが無いときの true</returns>
    private static bool IsReachable(ProbeOutcome outcome, int armIndex)
    {
        var span = outcome.Probe.Arms[armIndex].Span;
        return !outcome.IsUnreachable(armIndex)
            && !outcome.Diagnostics.Any(diagnostic =>
                diagnostic.Severity == DiagnosticSeverity.Error
                && span.Contains(diagnostic.Location.SourceSpan)
            );
    }
}
