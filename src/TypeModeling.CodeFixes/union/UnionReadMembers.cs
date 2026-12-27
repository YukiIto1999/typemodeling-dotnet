using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>一つの is の照合に書けない利用のために union の宣言の本体に書く HasValue と TryGetValue</summary>
internal static class UnionReadMembers
{
    /// <summary>tuple の型の pattern の型を表示する書式</summary>
    /// <remarks>理由: tuple の書き方の位置の pattern としての解析の回避</remarks>
    private static readonly SymbolDisplayFormat TupleFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.ExpandValueTuple
        );

    /// <summary>生成した member と同じ公開の契約の member の行</summary>
    /// <param name="member">生成した HasValue か TryGetValue</param>
    /// <param name="model">宣言の文書の semantic model</param>
    /// <param name="position">宣言の本体の中の位置</param>
    /// <param name="unit">字下げの一段</param>
    /// <returns>member の字下げを除いた行</returns>
    internal static IReadOnlyList<string> Lines(
        ISymbol member,
        SemanticModel model,
        int position,
        string unit
    )
    {
        if (member is not IMethodSymbol { Parameters: { Length: 1 } parameters })
            return ["public bool HasValue => Value is not null;"];

        var type = parameters[0].Type;
        var pattern = type switch
        {
            { TypeKind: TypeKind.Dynamic } => "object",
            { IsTupleType: true } => type.ToDisplayString(TupleFormat),
            _ => MigrationSyntax.TypeText(
                type.WithNullableAnnotation(NullableAnnotation.NotAnnotated),
                model,
                position
            ),
        };
        var parameter = MigrationSyntax.TypeText(type, model, position);
        var missing =
            type is ITypeParameterSymbol && model.GetNullableContext(position).AnnotationsEnabled()
                ? "default!"
                : "default";
        return
        [
            $"public bool TryGetValue(out {parameter} value)",
            "{",
            $"{unit}if (Value is {pattern} matched)",
            unit + "{",
            $"{unit}{unit}value = matched;",
            $"{unit}{unit}return true;",
            unit + "}",
            string.Empty,
            $"{unit}value = {missing};",
            $"{unit}return false;",
            "}",
        ];
    }
}
