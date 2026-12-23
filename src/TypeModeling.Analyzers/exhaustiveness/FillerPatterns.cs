using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>閉じた型が取りえない値の領域を覆う pattern の生成</summary>
/// <remarks>閉じた型の全ての派生や member を扱った arm に、この pattern を足すと compiler が網羅と判定する</remarks>
internal static class FillerPatterns
{
    /// <summary>位置ごとの、存在しない値の領域を覆う pattern</summary>
    /// <param name="positions">pattern が型を調べる部分値の位置</param>
    /// <param name="typeText">派生の参照の可否を判定する switch の位置の文脈</param>
    /// <param name="compilation">派生を探す compilation</param>
    /// <param name="opened">外の assembly で NonExhaustive を付けた enum の名前の無い値を覆わないなら true</param>
    /// <returns>入力全体に当てる、元の arm の前と後に置く pattern の文字列</returns>
    internal static FillerPlan For(
        IEnumerable<PatternPosition> positions,
        TypeText typeText,
        Compilation compilation,
        bool opened
    )
    {
        var context = new Context(typeText, compilation, opened);
        var leaves = positions
            .SelectMany(position =>
                PositionLeaves(position, context)
                    .Select(leaf => leaf with { Pattern = position.Path.Wrap(leaf.Pattern) })
            )
            .Distinct()
            .ToArray();
        return new(
            [.. leaves.Where(leaf => !leaf.AfterArms).Select(leaf => leaf.Pattern)],
            [.. leaves.Where(leaf => leaf.AfterArms).Select(leaf => leaf.Pattern)]
        );
    }

    /// <summary>一つの位置に当てる、存在しない値の領域を覆う pattern</summary>
    /// <param name="position">pattern が型を調べる部分値の位置</param>
    /// <param name="context">pattern を作る switch の文脈</param>
    /// <returns>部分値に当てる pattern</returns>
    private static IEnumerable<Leaf> PositionLeaves(PatternPosition position, Context context) =>
        position.Union is { } union
            ? UnionLeaves(union, position.MatchesUnion, context)
            : Leaves(position.Type, context);

    /// <summary>union 型の位置に当てる、case 型でない値と値を持たない case 型を覆う pattern</summary>
    /// <param name="union">union 型</param>
    /// <param name="matchesUnion">言語が union 型の値への pattern を Value に当てる位置なら true</param>
    /// <param name="context">pattern を作る switch の文脈</param>
    /// <returns>位置に当てる pattern</returns>
    /// <remarks>
    /// C# 15 の「Union exhaustiveness」と同じく、union 型は case 型で尽くされるとみなす。
    /// 言語が union の照合を持つなら compiler が既にそうみなすので、case 型でない値を覆う pattern は足さない。
    /// null は default の union の Value で取りうる値なので覆わず、null の arm を到達できるまま残す
    /// </remarks>
    private static IEnumerable<Leaf> UnionLeaves(
        INamedTypeSymbol union,
        bool matchesUnion,
        Context context
    )
    {
        var caseTypes = UnionTypeSet.CaseTypes(union);
        var leaves = caseTypes
            .SelectMany(caseType => Leaves(caseType, context))
            .Concat(caseTypes.Where(Uninhabited.Is).Select(caseType => new Leaf(TypeText.Render(caseType), AfterArms: true)));
        if (matchesUnion)
            return leaves;

        var names = caseTypes.Select(TypeText.Render);
        return leaves.Prepend(new Leaf($"not ({string.Join(" or ", names)} or null)", AfterArms: false));
    }

    /// <summary>部分値の位置に当てる、存在しない値の領域を覆う pattern</summary>
    /// <param name="type">その位置で pattern が受け取る型</param>
    /// <param name="context">pattern を作る switch の文脈</param>
    /// <returns>部分値に当てる pattern</returns>
    /// <remarks>
    /// NonEmptyList は要素を必ず持つので、list pattern を持つ言語では空の list の pattern で覆う。
    /// 開いた試験では、外の assembly で NonExhaustive を付けた enum の名前の無い値を後から足す member とみなして残す
    /// </remarks>
    private static IEnumerable<Leaf> Leaves(ITypeSymbol? type, Context context)
    {
        if (context.TypeText.HasListPatterns && DomainType.Is(type, DomainType.NonEmptyListMetadataName))
            return [new Leaf("[]", AfterArms: false)];

        if (ClosedTypeSet.EffectiveClosedType(type) is not { } closedType)
            return [];

        var typeName = TypeText.Render(type!);
        if (closedType.TypeKind == TypeKind.Enum)
            return context.Opened && NonExhaustiveTypes.IsForeign(closedType, context.Compilation.Assembly) ? [] : EnumLeaf(typeName, closedType);

        return ClassLeaves(typeName, closedType, context);
    }

    /// <summary>閉じた enum の名前のない値を覆う pattern</summary>
    /// <param name="typeName">その位置の型の名前</param>
    /// <param name="closedEnum">閉じた enum</param>
    /// <returns>名前のない値を覆う pattern</returns>
    private static IEnumerable<Leaf> EnumLeaf(string typeName, INamedTypeSymbol closedEnum)
    {
        var members = closedEnum
            .GetMembers()
            .OfType<IFieldSymbol>()
            .Where(field => field.HasConstantValue)
            .Select(TypeText.RenderEnumMember);
        return [new Leaf($"{typeName} and not ({string.Join(" or ", members)})", AfterArms: false)];
    }

    /// <summary>閉じた class の、名前の挙がらない派生を覆う pattern</summary>
    /// <param name="typeName">その位置の型の名前</param>
    /// <param name="closedClass">閉じた class</param>
    /// <param name="context">pattern を作る switch の文脈</param>
    /// <returns>この型と、閉じた派生の型ごとの pattern と、値を持たない派生の pattern。派生を挙げられない、または派生を持たないなら空</returns>
    private static IEnumerable<Leaf> ClassLeaves(
        string typeName,
        INamedTypeSymbol closedClass,
        Context context
    )
    {
        var subtypes = PossibleSubtypes(closedClass, context.TypeText, context.Compilation);
        if (subtypes.IsEmpty)
            return [];

        var names = subtypes.Select(subtype => TypeText.Render(subtype));
        var own = new Leaf($"{typeName} and not ({string.Join(" or ", names)})", AfterArms: false);
        return subtypes
            .Where(ClosedTypeSet.IsClosedClass)
            .SelectMany(subtype => Leaves(subtype, context))
            .Concat(subtypes.Where(Uninhabited.Is).Select(subtype => new Leaf(TypeText.Render(subtype), AfterArms: true)))
            .Prepend(own);
    }

    /// <summary>switch の位置で取りうる、閉じた class の直接の派生</summary>
    /// <param name="closedClass">閉じた class</param>
    /// <param name="typeText">参照の可否を判定する switch の位置の文脈</param>
    /// <param name="compilation">派生を探す compilation</param>
    /// <returns>取りうる派生の構築形。全ての派生を名前で挙げられなければ空</returns>
    internal static ImmutableArray<INamedTypeSymbol> PossibleSubtypes(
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
    /// <param name="AfterArms">値を持たない型を覆い、元の arm の後に置くなら true</param>
    private readonly record struct Leaf(string Pattern, bool AfterArms);

    /// <summary>pattern を作る switch の文脈</summary>
    /// <param name="TypeText">派生の参照の可否を判定する switch の位置の文脈</param>
    /// <param name="Compilation">派生を探す compilation</param>
    /// <param name="Opened">外の assembly で NonExhaustive を付けた enum の名前の無い値を覆わないなら true</param>
    private sealed record Context(TypeText TypeText, Compilation Compilation, bool Opened);
}
