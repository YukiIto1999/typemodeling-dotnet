using System.Linq;
using Microsoft.CodeAnalysis;
using TypeModeling.Analyzers.Facts;
using TypeModeling.Analyzers.Generation.NestedCase;
using TypeModeling.Analyzers.Generation.Union;
using static TypeModeling.Analyzers.Facts.Derivation;

namespace TypeModeling.Analyzers.Generation.Derivation;

/// <summary>閉じた型と union の case の並びによる順序</summary>
internal sealed partial class DerivationSource
{
    /// <summary>case の順の先の決定
    /// 同じ case での根の状態・次に case 自身の状態の比較</summary>
    /// <remarks>基底を補う前の入れ子の case も拾う対象
    /// 理由: 他の generator の出力の不可視</remarks>
    private void AppendClosedOrder()
    {
        var cases = type.GetTypeMembers()
            .Where(nested =>
                nested.Arity == 0
                && (
                    SymbolEqualityComparer.Default.Equals(nested.BaseType, type)
                    || NestedCaseShape.Classify(nested) == NestedCaseKind.Completable
                )
            )
            .OrderBy(nested => nested.Locations[0].SourceSpan.Start)
            .ToArray();
        foreach (var nested in cases)
        {
            var name = Display(nested);
            _source.AppendLine(
                $"        if ((this is {name}) != (other is {name})) return this is {name} ? -1 : 1;"
            );
        }
        AppendComparisons(Fields(type), "this", "other");
        for (var index = 0; index < cases.Length; index++)
        {
            var nested = cases[index];
            var name = Display(nested);
            var left = $"left{index}";
            var right = $"right{index}";
            _source.AppendLine($"        if (this is {name} {left} && other is {name} {right})");
            _source.AppendLine("        {");
            if (nested.IsAbstract)
                _source.AppendLine(
                    $"            return {Collections}.Comparer<{name}>.Default.Compare({left}, {right});"
                );
            else
                AppendComparisons(
                    Fields(nested).Where(field => Readable(field, type, compilation)),
                    left,
                    right
                );
            _source.AppendLine("        }");
        }
    }

    /// <summary>union の case の宣言順での値の照合
    /// Nullable の値の基底値の型での box</summary>
    private void AppendUnionOrder()
    {
        var methods = UnionDeclarationShape.CaseMethods(type);
        var cases = UnionTypeSet
            .CaseTypes(type)
            .Concat(methods.Select(method => method.Parameters[0].Type));
        var provider = UnionTypeSet.MemberProvider(type);
        var left = provider is null ? "this" : $"(({Display(provider)})this)";
        var right = provider is null ? "other" : $"(({Display(provider)})other)";
        _source.AppendLine($"        var left = {left}.Value;");
        _source.AppendLine($"        var right = {right}.Value;");
        _source.AppendLine("        if (left is null) return right is null ? 0 : -1;");
        _source.AppendLine("        if (right is null) return 1;");
        var index = 0;
        foreach (var item in cases)
        {
            var pattern = item
                is INamedTypeSymbol
                {
                    OriginalDefinition.SpecialType: SpecialType.System_Nullable_T
                } nullable
                ? nullable.TypeArguments[0]
                : item;
            var name = pattern.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            _source.AppendLine($"        if (left is {name} left{index})");
            _source.AppendLine(
                $"            return right is {name} right{index} ? {Compare(pattern, $"left{index}", $"right{index}")} : -1;"
            );
            _source.AppendLine($"        if (right is {name}) return 1;");
            index++;
        }
    }
}
