using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>switch の arm の pattern が型を調べる部分値の位置の収集</summary>
internal static class PositionCollector
{
    /// <summary>switch 式か switch 文の入力と、全ての arm か case のラベルの pattern から集めた位置</summary>
    /// <param name="operation">位置を集める switch 式か switch 文</param>
    /// <returns>pattern が型を調べる部分値の位置。重複は足す pattern の段階で除く。switch でなければ空で入れ子が NestingLimit.Depth を超えれば null</returns>
    /// <remarks>
    /// 閉じた型の値を絞る部分 pattern は、その位置の型を入力の型に持つので、絞った後の型は位置に数えない。
    /// not の内側だけに現れる位置は他の arm が調べないので、そこに存在しない値を足しても網羅の判定は変わらない。
    /// 定数の case のラベルは型を調べないので、位置は入力だけになる。
    /// null の switch は位置の一覧が一部だけなので呼び出し側での網羅の判定の対象外
    /// </remarks>
    internal static ImmutableArray<PatternPosition>? Collect(IOperation? operation) =>
        operation switch
        {
            ISwitchExpressionOperation switchExpression => Collect(
                switchExpression.Value,
                switchExpression.Arms.Select(arm => arm.Pattern)
            ),
            ISwitchOperation switchStatement => Collect(
                switchStatement.Value,
                switchStatement
                    .Cases.SelectMany(section => section.Clauses)
                    .OfType<IPatternCaseClauseOperation>()
                    .Select(clause => clause.Pattern)
            ),
            _ => [],
        };

    /// <summary>switch の入力と arm の pattern から集めた位置</summary>
    /// <param name="value">switch の入力の式</param>
    /// <param name="patterns">全ての arm か case のラベルの pattern</param>
    /// <returns>pattern が型を調べる部分値の位置で入れ子が NestingLimit.Depth を超えれば null</returns>
    private static ImmutableArray<PatternPosition>? Collect(
        IOperation value,
        IEnumerable<IPatternOperation> patterns
    )
    {
        var unionMatching = CSharp15.HasUnions(value.Syntax.SyntaxTree);
        var positions = new List<PatternPosition> { At(PatternPath.Root, value.Type, value, unionMatching) };
        if (!AddTupleElements(positions, value, PatternPath.Root, unionMatching, 0))
            return null;

        foreach (var pattern in patterns)
        {
            var complete = PatternWalk.Run(
                pattern,
                PatternPath.Root,
                intoOpaque: false,
                visit => positions.Add(At(visit.Path, visit.Pattern.InputType, null, unionMatching))
            );
            if (!complete)
                return null;
        }

        return [.. positions];
    }

    /// <summary>組の式の入力の各要素と入れ子の組の要素の位置の追加</summary>
    /// <param name="positions">位置を足す一覧</param>
    /// <param name="value">位置の式</param>
    /// <param name="path">入力から位置の式への経路</param>
    /// <param name="unionMatching">言語が union 型の値への pattern を Value に当てるなら true</param>
    /// <param name="depth">入力の組からの入れ子の深さ</param>
    /// <returns>全ての要素を足したら true で組の入れ子が NestingLimit.Depth を超えたら false</returns>
    /// <remarks>組の式の要素は式のまま残るので入れ子の組の中の union の Value の参照も位置になる</remarks>
    private static bool AddTupleElements(
        List<PatternPosition> positions,
        IOperation value,
        PatternPath path,
        bool unionMatching,
        int depth
    )
    {
        if (value is not ITupleOperation tuple)
            return true;

        if (depth > NestingLimit.Depth)
            return false;

        for (var index = 0; index < tuple.Elements.Length; index++)
        {
            var element = tuple.Elements[index];
            var elementPath = path.Element(null, index, tuple.Elements.Length);
            positions.Add(At(elementPath, element.Type, element, unionMatching));
            if (!AddTupleElements(positions, element, elementPath, unionMatching, depth + 1))
                return false;
        }

        return true;
    }

    /// <summary>部分値の位置と、その位置の値が属する union 型</summary>
    /// <param name="path">入力から部分値への経路</param>
    /// <param name="type">その位置で pattern が受け取る型。型のない式なら null</param>
    /// <param name="operation">その位置の式。式が分からなければ null</param>
    /// <param name="unionMatching">言語が union 型の値への pattern を Value に当てるなら true</param>
    /// <returns>union 型の Value の参照か、言語が Value に pattern を当てる union 型の位置なら、その union 型を持つ位置</returns>
    private static PatternPosition At(
        PatternPath path,
        ITypeSymbol? type,
        IOperation? operation,
        bool unionMatching
    )
    {
        if (UnionOfValue(operation) is { } valueUnion)
            return new(path, type, valueUnion);

        return MatchedUnion(type, unionMatching) is { } matchedUnion
            ? new(path, type, matchedUnion, MatchesUnion: true)
            : new(path, type);
    }

    /// <summary>C# 15 の union の照合で、位置に当てた pattern が Value に当たる union 型</summary>
    /// <param name="type">位置の型。型のない式なら null</param>
    /// <param name="unionMatching">言語が union 型の値への pattern を Value に当てるなら true</param>
    /// <returns>言語が union の照合を持ち、位置の型が union 型なら、その union 型。それ以外は null</returns>
    internal static INamedTypeSymbol? MatchedUnion(ITypeSymbol? type, bool unionMatching) =>
        unionMatching && type is INamedTypeSymbol named && UnionTypeSet.IsUnion(named) ? named : null;

    /// <summary>union 型の Value を参照する operation の union 型</summary>
    /// <param name="operation">参照を調べる operation。式が分からなければ null</param>
    /// <returns>union 型か、その union member provider の Value の参照なら、その union 型。それ以外は null</returns>
    internal static INamedTypeSymbol? UnionOfValue(IOperation? operation)
    {
        if (
            operation
            is not IPropertyReferenceOperation { Property: { ContainingType: { } owner } property }
        )
            return null;

        var union = UnionTypeSet.IsUnion(owner) ? owner : owner.ContainingType;
        return
            UnionTypeSet.IsUnion(union)
            && SymbolEqualityComparer.Default.Equals(UnionTypeSet.ValueProperty(union), property)
            ? union
            : null;
    }
}
