using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>外の assembly で NonExhaustive を付けた型の位置で、case を挙げる部分 pattern の探索と無効化</summary>
/// <remarks>
/// 後から足す case は、挙げた case のどれにも当たらない値になる。
/// case を挙げる部分 pattern を null にだけ当たるものへ書き換えると、compiler はその位置に挙げた case の外の値が残るかを判定する。
/// not の内側は挙げた case の外の値も受け取るので書き換えない。designation は when 節と本体が参照するので残す
/// </remarks>
internal static class OpenedCases
{
    /// <summary>switch の arm と case のラベルで、書き換える部分 pattern と、外の非網羅の型の名前</summary>
    /// <param name="operation">switch 式か switch 文</param>
    /// <param name="assembly">解析する compilation の assembly</param>
    /// <returns>書き換える構文と型の名前
    /// 外の非網羅の型の位置が無いか入れ子が NestingLimit.Depth を超えるか部分 pattern の数が PatternBudget.Elements を超えれば型の名前は空</returns>
    internal static (ImmutableArray<SyntaxNode> Nodes, ImmutableArray<string> Types) Find(IOperation? operation, IAssemblySymbol assembly)
    {
        var (value, patterns) = operation switch
        {
            ISwitchExpressionOperation switchExpression => (switchExpression.Value, switchExpression.Arms.Select(arm => arm.Pattern)),
            ISwitchOperation switchStatement => (
                switchStatement.Value,
                switchStatement.Cases.SelectMany(section => section.Clauses).OfType<IPatternCaseClauseOperation>().Select(clause => clause.Pattern)),
            _ => (null, []),
        };
        if (value is null)
            return ([], []);

        var unionMatching = CSharp15.HasUnions(value.Syntax.SyntaxTree);
        var scan = new Scan(PositionCollector.UnionOfValue(value), unionMatching, assembly, [], new(SymbolEqualityComparer.Default), new());
        if (!patterns.All(pattern => Collect(pattern, scan)))
            return ([], []);

        foreach (var root in Roots(value, unionMatching).Where(root => NonExhaustiveTypes.IsForeign(root, assembly)))
            scan.Types.Add(root);

        return (
            [.. scan.Nodes.Distinct()],
            [.. scan.Types.Select(type => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)).OrderBy(name => name, System.StringComparer.Ordinal)]
        );
    }

    /// <summary>一つの arm か case のラベルの pattern の記録</summary>
    /// <param name="pattern">switch の入力に当てた pattern</param>
    /// <param name="scan">記録する探索の状態</param>
    /// <returns>全ての部分 pattern を記録したら true で入れ子か部分 pattern の数が上限を超えたら false</returns>
    private static bool Collect(IPatternOperation pattern, Scan scan) =>
        PatternWalk.Run(
            pattern,
            PatternPath.Root,
            intoOpaque: false,
            visit =>
            {
                if (!visit.IsPosition)
                    return;

                var root = Root(visit.Pattern.InputType, ReferenceEquals(visit.Pattern, pattern) ? scan.ScrutineeUnion : null, scan.UnionMatching);
                if (root is null || !NonExhaustiveTypes.IsForeign(root, scan.Assembly))
                    return;

                scan.Types.Add(root);
                scan.Nodes.AddRange(CaseNames(visit.Pattern, root, 0).Select(Target));
            },
            scan.Budget);

    /// <summary>case を挙げる部分 pattern を、null にだけ当たる pattern にした構文</summary>
    /// <param name="node">pattern か、型を挙げる定数の case のラベル</param>
    /// <returns>designation を残し、null の pattern と and で結んだ構文</returns>
    internal static SyntaxNode Neutralize(SyntaxNode node) =>
        node switch
        {
            CaseSwitchLabelSyntax label => SyntaxFactory.CasePatternSwitchLabel(
                    label.Keyword,
                    NullAnd(SyntaxFactory.ConstantPattern(label.Value.WithoutTrivia())),
                    null,
                    label.ColonToken)
                .WithTriviaFrom(label),
            PatternSyntax pattern => NullAnd(pattern.WithoutTrivia()).WithTriviaFrom(pattern),
            _ => node,
        };

    /// <summary>null の pattern と and で結んだ pattern</summary>
    /// <param name="pattern">結ぶ pattern</param>
    /// <returns>null and (pattern)</returns>
    private static BinaryPatternSyntax NullAnd(PatternSyntax pattern) =>
        SyntaxFactory.BinaryPattern(
            SyntaxKind.AndPattern,
            SyntaxFactory.ConstantPattern(SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression)),
            SyntaxFactory.ParenthesizedPattern(pattern));

    /// <summary>書き換える構文</summary>
    /// <param name="pattern">case を挙げる部分 pattern</param>
    /// <returns>pattern の構文か、定数の case のラベルなら、そのラベル</returns>
    private static SyntaxNode Target(IPatternOperation pattern) =>
        pattern.Syntax is ExpressionSyntax { Parent: CaseSwitchLabelSyntax label } ? label : pattern.Syntax;

    /// <summary>switch の入力と組の要素の位置の、case を持つ型</summary>
    /// <param name="value">switch の入力の式</param>
    /// <param name="unionMatching">言語が union 型の値への pattern を Value に当てるなら true</param>
    /// <returns>arm が書かれていない位置も含む、case を持つ型</returns>
    private static IEnumerable<INamedTypeSymbol> Roots(IOperation value, bool unionMatching)
    {
        if (Root(value.Type, PositionCollector.UnionOfValue(value), unionMatching) is { } root)
            yield return root;

        if (value is not ITupleOperation tuple)
            yield break;

        foreach (var element in tuple.Elements)
        {
            if (Root(element.Type, PositionCollector.UnionOfValue(element), unionMatching) is { } elementRoot)
                yield return elementRoot;
        }
    }

    /// <summary>位置の case を持つ型</summary>
    /// <param name="type">位置の型。型のない式なら null</param>
    /// <param name="valueUnion">位置が union 型の Value の参照なら、その union 型</param>
    /// <param name="unionMatching">言語が union 型の値への pattern を Value に当てるなら true</param>
    /// <returns>閉じた class、閉じた enum、union 型。それ以外は null</returns>
    private static INamedTypeSymbol? Root(ITypeSymbol? type, INamedTypeSymbol? valueUnion, bool unionMatching) =>
        valueUnion
        ?? PositionCollector.MatchedUnion(type, unionMatching)
        ?? ClosedTypeSet.EffectiveClosedType(TypeLineage.WithoutNullable(type));

    /// <summary>位置に当てた pattern のうち、case を挙げる部分 pattern</summary>
    /// <param name="pattern">位置に当てた pattern</param>
    /// <param name="root">位置の case を持つ閉じた class か union 型</param>
    /// <param name="depth">位置に当てた pattern からの and と or の入れ子の深さ</param>
    /// <returns>case を挙げる型の pattern と、それを含む and の pattern。enum の位置と入れ子が NestingLimit.Depth を超える部分では空</returns>
    /// <remarks>enum は名前の無い値を compiler が既に残すので、足す pattern を省いて開く</remarks>
    private static IEnumerable<IPatternOperation> CaseNames(IPatternOperation pattern, INamedTypeSymbol root, int depth)
    {
        if (root.TypeKind == TypeKind.Enum || depth > NestingLimit.Depth)
            return [];

        return pattern switch
        {
            IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.Or } or => CaseNames(or.LeftPattern, root, depth + 1).Concat(CaseNames(or.RightPattern, root, depth + 1)),
            IBinaryPatternOperation and => CaseNames(and.LeftPattern, root, depth + 1).Any() || CaseNames(and.RightPattern, root, depth + 1).Any() ? [and] : [],
            ITypePatternOperation type when NamesCase(type.MatchedType, type.InputType, root) => [pattern],
            IDeclarationPatternOperation { MatchedType: { } matched } declaration when NamesCase(matched, declaration.InputType, root) => [pattern],
            IRecursivePatternOperation recursive when NamesCase(recursive.MatchedType, recursive.InputType, root) => [pattern],
            _ => [],
        };
    }

    /// <summary>switch の pattern から集める、書き換える部分 pattern と外の非網羅の型</summary>
    /// <param name="ScrutineeUnion">switch の入力が union 型の Value の参照なら、その union 型</param>
    /// <param name="UnionMatching">言語が union 型の値への pattern を Value に当てるなら true</param>
    /// <param name="Assembly">解析する compilation の assembly</param>
    /// <param name="Nodes">書き換える構文</param>
    /// <param name="Types">外の非網羅の型</param>
    /// <param name="Budget">全ての arm と case のラベルの巡回で分け合う部分 pattern の数の予算</param>
    private sealed record Scan(
        INamedTypeSymbol? ScrutineeUnion,
        bool UnionMatching,
        IAssemblySymbol Assembly,
        List<SyntaxNode> Nodes,
        HashSet<INamedTypeSymbol> Types,
        PatternBudget Budget
    );

    /// <summary>型が位置の case を挙げるかの判定</summary>
    /// <param name="tested">pattern が調べる型</param>
    /// <param name="input">pattern が受け取る型</param>
    /// <param name="root">位置の case を持つ閉じた class か union 型</param>
    /// <returns>位置の型そのものでなく、閉じた class の派生か union 型の case 型の範囲の型なら true</returns>
    private static bool NamesCase(ITypeSymbol tested, ITypeSymbol input, INamedTypeSymbol root) =>
        !TypeLineage.Same(tested, input) &&
        (UnionTypeSet.IsUnion(root)
            ? UnionTypeSet.CaseTypes(root).Any(caseType => TypeLineage.IsAtOrBelow(tested, caseType))
            : !TypeLineage.Same(tested, root) && TypeLineage.IsAtOrBelow(tested, root));
}
