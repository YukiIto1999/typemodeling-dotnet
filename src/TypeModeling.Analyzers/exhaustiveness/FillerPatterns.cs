using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>閉じた型が取りえない値の領域を覆う pattern の生成</summary>
/// <remarks>閉じた型の全ての派生や member を扱った arm に足すと compiler が網羅と判定する pattern</remarks>
public static class FillerPatterns
{
    /// <summary>位置ごとの存在しない値の領域を覆う pattern</summary>
    /// <param name="positions">pattern が型を調べる部分値の位置</param>
    /// <param name="typeText">派生の参照の可否を判定する switch の位置の文脈</param>
    /// <param name="compilation">派生を探す compilation</param>
    /// <param name="opened">外の assembly で NonExhaustive を付けた enum の名前の無い値を覆わないなら true</param>
    /// <returns>入力全体に当てて元の arm の前と後に置く pattern の文字列
    /// 閉じた class の階層が NestingLimit.Depth より深いときの null</returns>
    /// <remarks>覆う pattern の一部だけを足した試験は網羅でない値を誤って示すので null の switch は試験の対象外</remarks>
    internal static FillerPlan? For(
        IEnumerable<PatternPosition> positions,
        TypeText typeText,
        Compilation compilation,
        bool opened
    )
    {
        var context = new Context(typeText, compilation, opened);
        var leaves = new List<Leaf>();
        var positionLeaves = new List<Leaf>();
        foreach (var position in positions)
        {
            positionLeaves.Clear();
            if (!PositionLeaves(position, context, positionLeaves))
                return null;

            leaves.AddRange(
                positionLeaves.Select(leaf =>
                    leaf with
                    {
                        Pattern = position.Path.Wrap(leaf.Pattern),
                    }
                )
            );
        }

        var distinct = leaves.Distinct().ToArray();
        return new(
            [.. distinct.Where(leaf => !leaf.AfterArms).Select(leaf => leaf.Pattern)],
            [.. distinct.Where(leaf => leaf.AfterArms).Select(leaf => leaf.Pattern)]
        );
    }

    /// <summary>一つの位置に当てる存在しない値の領域を覆う pattern の追加</summary>
    /// <param name="position">pattern が型を調べる部分値の位置</param>
    /// <param name="context">pattern を作る switch の文脈</param>
    /// <param name="leaves">部分値に当てる pattern を足す一覧</param>
    /// <returns>全ての pattern を足したら true で閉じた class の階層が上限より深ければ false</returns>
    private static bool PositionLeaves(
        PatternPosition position,
        Context context,
        List<Leaf> leaves
    ) =>
        position.Union is { } union
            ? UnionLeaves(union, position.MatchesUnion, context, leaves)
            : Leaves(position.Type, context, leaves, 0);

    /// <summary>union 型の位置に当てる case 型でない値と値を持たない case 型を覆う pattern</summary>
    /// <param name="union">union 型</param>
    /// <param name="matchesUnion">言語が union 型の値への pattern を Value に当てる位置なら true</param>
    /// <param name="context">pattern を作る switch の文脈</param>
    /// <param name="leaves">位置に当てる pattern を足す一覧</param>
    /// <returns>全ての pattern を足したら true で case 型の閉じた class の階層が上限より深ければ false</returns>
    /// <remarks>
    /// C# 15 の「Union exhaustiveness」と同じ union 型の case 型での尽くしの扱い
    /// 言語が union の照合を持つときの case 型でない値を覆う pattern の省略
    /// 理由: compiler の既にある同じ扱い
    /// null は default の union の Value で取りうる値
    /// そのための null の非被覆と null の arm の到達の保持
    /// </remarks>
    private static bool UnionLeaves(
        INamedTypeSymbol union,
        bool matchesUnion,
        Context context,
        List<Leaf> leaves
    )
    {
        var caseTypes = UnionTypeSet.CaseTypes(union);
        if (!matchesUnion)
            leaves.Add(
                new Leaf(
                    $"not ({string.Join(" or ", caseTypes.Select(TypeText.Render))} or null)",
                    AfterArms: false
                )
            );

        if (!caseTypes.All(caseType => Leaves(caseType, context, leaves, 0)))
            return false;

        leaves.AddRange(
            caseTypes
                .Where(Uninhabited.Is)
                .Select(caseType => new Leaf(TypeText.Render(caseType), AfterArms: true))
        );
        return true;
    }

    /// <summary>部分値の位置に当てる存在しない値の領域を覆う pattern の追加</summary>
    /// <param name="type">その位置で pattern が受け取る型</param>
    /// <param name="context">pattern を作る switch の文脈</param>
    /// <param name="leaves">部分値に当てる pattern を足す一覧</param>
    /// <param name="depth">位置の型からたどった閉じた class の階層の深さ</param>
    /// <returns>全ての pattern を足したら true で閉じた class の階層が上限より深ければ false</returns>
    /// <remarks>
    /// list pattern を持つ言語での空の list の pattern による被覆
    /// 理由: NonEmptyList の要素の必在
    /// 開いた試験での外の assembly で NonExhaustive を付けた enum の名前の無い値の保持
    /// 後から足す member とみなした扱い
    /// </remarks>
    private static bool Leaves(ITypeSymbol? type, Context context, List<Leaf> leaves, int depth)
    {
        if (
            context.TypeText.HasListPatterns
            && DomainType.Is(type, DomainType.NonEmptyListMetadataName)
        )
        {
            leaves.Add(new Leaf("[]", AfterArms: false));
            return true;
        }

        if (ClosedTypeSet.EffectiveClosedType(type) is not { } closedType)
            return true;

        var typeName = TypeText.Render(type!);
        if (closedType.TypeKind == TypeKind.Enum)
        {
            if (
                !context.Opened
                || !NonExhaustiveTypes.IsForeign(closedType, context.Compilation.Assembly)
            )
                leaves.Add(EnumLeaf(typeName, closedType));

            return true;
        }

        return ClassLeaves(typeName, closedType, context, leaves, depth);
    }

    /// <summary>閉じた enum の名前のない値を覆う pattern</summary>
    /// <param name="typeName">その位置の型の名前</param>
    /// <param name="closedEnum">閉じた enum</param>
    /// <returns>名前のない値を覆う pattern</returns>
    private static Leaf EnumLeaf(string typeName, INamedTypeSymbol closedEnum)
    {
        var members = closedEnum
            .GetMembers()
            .OfType<IFieldSymbol>()
            .Where(field => field.HasConstantValue)
            .Select(TypeText.RenderEnumMember);
        return new Leaf($"{typeName} and not ({string.Join(" or ", members)})", AfterArms: false);
    }

    /// <summary>閉じた class の名前の挙がらない派生を覆う pattern の追加</summary>
    /// <param name="typeName">その位置の型の名前</param>
    /// <param name="closedClass">閉じた class</param>
    /// <param name="context">pattern を作る switch の文脈</param>
    /// <param name="leaves">この型と閉じた派生の型ごとの pattern と値を持たない派生の pattern を足す一覧
    /// 派生を挙げられないか派生を持たないときの追加の省略</param>
    /// <param name="depth">位置の型からたどった閉じた class の階層の深さ</param>
    /// <returns>全ての pattern を足したら true で閉じた class の階層が NestingLimit.Depth より深ければ false</returns>
    /// <remarks>閉じた派生の階層を利用者が宣言した深さで再帰するための深さの上限</remarks>
    private static bool ClassLeaves(
        string typeName,
        INamedTypeSymbol closedClass,
        Context context,
        List<Leaf> leaves,
        int depth
    )
    {
        if (depth > NestingLimit.Depth)
            return false;

        var subtypes = PossibleSubtypes(closedClass, context.TypeText, context.Compilation);
        if (subtypes.IsEmpty)
            return true;

        var names = subtypes.Select(subtype => TypeText.Render(subtype));
        leaves.Add(
            new Leaf($"{typeName} and not ({string.Join(" or ", names)})", AfterArms: false)
        );
        if (
            !subtypes
                .Where(ClosedTypeSet.IsClosedClass)
                .All(subtype => Leaves(subtype, context, leaves, depth + 1))
        )
            return false;

        leaves.AddRange(
            subtypes
                .Where(Uninhabited.Is)
                .Select(subtype => new Leaf(TypeText.Render(subtype), AfterArms: true))
        );
        return true;
    }

    /// <summary>switch の位置で取りうる閉じた class の直接の派生</summary>
    /// <param name="closedClass">閉じた class</param>
    /// <param name="typeText">参照の可否を判定する switch の位置の文脈</param>
    /// <param name="compilation">派生を探す compilation</param>
    /// <returns>取りうる派生の構築形
    /// 全ての派生を名前で挙げられなければ空</returns>
    public static ImmutableArray<INamedTypeSymbol> PossibleSubtypes(
        INamedTypeSymbol closedClass,
        TypeText typeText,
        Compilation compilation
    )
    {
        if (
            !ClosedSubtypes.TryGetDirectSubtypeDefinitions(
                closedClass.OriginalDefinition,
                compilation,
                out var definitions
            )
        )
            return [];

        var builder = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        foreach (var definition in definitions)
        {
            var candidate = SubtypeConstruction.Construct(definition, closedClass);
            if (candidate.Kind == SubtypeCandidateKind.Impossible)
                continue;

            if (candidate.Type is not { } subtype || !typeText.IsAccessible(subtype))
                return [];

            builder.Add(subtype);
        }

        return builder.ToImmutable();
    }

    /// <summary>位置に当てる一つの pattern</summary>
    /// <param name="Pattern">pattern の文字列</param>
    /// <param name="AfterArms">値を持たない型を覆って元の arm の後に置くときの true</param>
    private readonly record struct Leaf(string Pattern, bool AfterArms);

    /// <summary>pattern を作る switch の文脈</summary>
    /// <param name="TypeText">派生の参照の可否を判定する switch の位置の文脈</param>
    /// <param name="Compilation">派生を探す compilation</param>
    /// <param name="Opened">外の assembly で NonExhaustive を付けた enum の名前の無い値を覆わないなら true</param>
    private sealed record Context(TypeText TypeText, Compilation Compilation, bool Opened);
}
