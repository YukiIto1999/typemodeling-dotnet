using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>pattern の木にある全ての部分 pattern の、当たる部分値への経路を伴う巡回</summary>
/// <remarks>
/// 閉じた型の値を絞る部分 pattern は、その位置の型を入力の型に持つので、絞った後の型は経路に数えない。
/// 巡回は and と or の枝と、positional と property の部分 pattern をたどる。
/// not と list pattern の内側は、位置が当たる値の範囲を経路から決められないので、求めたときだけ Opaque として訪れる。
/// 入れ子が NestingLimit.Depth を超える pattern での深い部分 pattern を訪れない巡回の打ち切り
/// and と or の枝も一段と数える上限による受け取った側の再帰の深さの抑え
/// 訪問ごとの PatternBudget の減算と使い切った時点での兄弟を含む全ての枝の打ち切り
/// </remarks>
internal sealed class PatternWalk
{
    /// <summary>not と list pattern の内側も訪れるか</summary>
    private readonly bool _intoOpaque;

    /// <summary>訪れた pattern の受け取り</summary>
    private readonly Action<PatternVisit> _visit;

    /// <summary>訪れる部分 pattern の数の予算</summary>
    private readonly PatternBudget _budget;

    /// <summary>入れ子の深さか部分 pattern の数の上限を超えて巡回を打ち切ったか</summary>
    private bool _truncated;

    /// <summary>巡回の設定による初期化</summary>
    /// <param name="intoOpaque">not と list pattern の内側も訪れる場合に true</param>
    /// <param name="visit">訪れた pattern の受け取り</param>
    /// <param name="budget">訪れる部分 pattern の数の予算</param>
    private PatternWalk(bool intoOpaque, Action<PatternVisit> visit, PatternBudget budget)
    {
        _intoOpaque = intoOpaque;
        _visit = visit;
        _budget = budget;
    }

    /// <summary>pattern とその部分 pattern の巡回</summary>
    /// <param name="pattern">switch の入力に当てた pattern</param>
    /// <param name="path">pattern が当たる部分値への経路</param>
    /// <param name="intoOpaque">not と list pattern の内側も訪れる場合に true</param>
    /// <param name="visit">訪れた pattern の受け取り</param>
    /// <param name="budget">同じ switch の他の pattern の巡回と分け合う部分 pattern の数の予算。省略時はこの pattern だけの予算</param>
    /// <returns>全ての部分 pattern を訪れたら true で入れ子の深さか予算の上限で巡回を打ち切ったら false</returns>
    /// <remarks>false の巡回で訪れた pattern は木の一部だけなので、受け取った側はその pattern の判定を捨てて未判定として扱う</remarks>
    internal static bool Run(
        IPatternOperation pattern,
        PatternPath path,
        bool intoOpaque,
        Action<PatternVisit> visit,
        PatternBudget? budget = null
    )
    {
        var walk = new PatternWalk(intoOpaque, visit, budget ?? new PatternBudget());
        walk.Visit(pattern, path, true, false, 0);
        return !walk._truncated;
    }

    /// <summary>pattern の訪問と、部分 pattern の巡回</summary>
    /// <param name="pattern">訪れる pattern</param>
    /// <param name="path">pattern が当たる部分値への経路</param>
    /// <param name="isPosition">部分値に当てた pattern の最上位なら true</param>
    /// <param name="opaque">not か list pattern の内部を通る経路なら true</param>
    /// <param name="depth">入力に当てた pattern からの入れ子の深さ</param>
    private void Visit(IPatternOperation pattern, PatternPath path, bool isPosition, bool opaque, int depth)
    {
        if (_truncated)
            return;

        if (depth > NestingLimit.Depth || !_budget.TrySpend())
        {
            _truncated = true;
            return;
        }

        _visit(new PatternVisit(path, pattern, isPosition, opaque));
        var inner = depth + 1;
        switch (pattern)
        {
            case IBinaryPatternOperation binary:
                Visit(binary.LeftPattern, path, false, opaque, inner);
                Visit(binary.RightPattern, path, false, opaque, inner);
                break;
            case INegatedPatternOperation negation when _intoOpaque:
                Visit(negation.Pattern, path, false, true, inner);
                break;
            case IRecursivePatternOperation recursive:
                VisitRecursive(recursive, path, opaque, inner);
                break;
            case IListPatternOperation list when _intoOpaque:
                VisitList(list, path, inner);
                break;
            case ISlicePatternOperation { Pattern: { } slice } when _intoOpaque:
                Visit(slice, path, true, true, inner);
                break;
        }
    }

    /// <summary>positional と property の部分 pattern の巡回</summary>
    /// <param name="recursive">調べる recursive pattern</param>
    /// <param name="path">pattern が当たる部分値への経路</param>
    /// <param name="opaque">not か list pattern の内部を通る経路なら true</param>
    /// <param name="depth">部分 pattern の入れ子の深さ</param>
    private void VisitRecursive(IRecursivePatternOperation recursive, PatternPath path, bool opaque, int depth)
    {
        var narrowing = Narrowing(recursive);
        var elements = recursive.DeconstructionSubpatterns;
        for (var index = 0; index < elements.Length && !_truncated; index++)
            Visit(elements[index], path.Element(narrowing, index, elements.Length), true, opaque, depth);

        foreach (var property in recursive.PropertySubpatterns)
        {
            if (_truncated)
                return;

            if (MemberPath(property.Member, path, narrowing) is { } memberPath)
                Visit(property.Pattern, memberPath, true, opaque, depth);
        }
    }

    /// <summary>list pattern の要素の巡回</summary>
    /// <param name="list">調べる list pattern</param>
    /// <param name="path">pattern が当たる部分値への経路</param>
    /// <param name="depth">要素の pattern の入れ子の深さ</param>
    /// <remarks>要素の位置は list の長さと並びに依存するので、全ての要素を Opaque として訪れる</remarks>
    private void VisitList(IListPatternOperation list, PatternPath path, int depth)
    {
        var elements = list.Patterns;
        for (var index = 0; index < elements.Length && !_truncated; index++)
            Visit(elements[index], path.Element(null, index, elements.Length), true, true, depth);
    }

    /// <summary>recursive pattern に書く型</summary>
    /// <param name="recursive">型を書く recursive pattern</param>
    /// <returns>入力の型を絞る型の名前。絞らないなら null</returns>
    private static string? Narrowing(IRecursivePatternOperation recursive)
    {
        var matched = recursive.MatchedType;
        if (
            matched.IsTupleType
            || SymbolEqualityComparer.Default.Equals(matched, recursive.InputType)
        )
            return null;

        return TypeText.Render(matched);
    }

    /// <summary>property pattern の member を足した経路</summary>
    /// <param name="member">property pattern の member の参照</param>
    /// <param name="path">property pattern が当たる部分値への経路</param>
    /// <param name="narrowing">property pattern に書く型</param>
    /// <returns>member の先の部分値への経路。member を解決できなければ null</returns>
    /// <remarks>compiler は <c>{ A.B: p }</c> を <c>{ A: { B: p } }</c> の入れ子として表すので、member は一段ずつ現れる</remarks>
    private static PatternPath? MemberPath(
        IOperation member,
        PatternPath path,
        string? narrowing
    ) =>
        member is IMemberReferenceOperation reference
            ? path.Property(narrowing, reference.Member.Name)
            : null;
}
