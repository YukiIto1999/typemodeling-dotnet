using System.Text;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Generation.Union;

/// <summary>値型の case を持つ union の TryGetValue の source</summary>
/// <remarks>
/// 調べる場所: 取り出す型の値を持ちうる保持の場所だけ
/// 取り出す型の field: 判別子の比較(boxing なし)
/// 参照型の case の値: 型の pattern(boxing なし)
/// 他の値型の field: 全ての field を一度だけ並べる generic な helper の呼び出し
/// 値型の case の値の参照型としての取り出し: 取り出す値そのものの boxing
/// </remarks>
internal sealed partial class UnionStorage
{
    /// <summary>取り出す型の TryGetValue の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="access">取り出す型</param>
    /// <returns>他の値型の field を helper で調べるなら true</returns>
    private bool AppendTryGetValue(StringBuilder builder, ITypeSymbol access)
    {
        var parameterType =
            _annotations && access is { IsReferenceType: true } and not ITypeParameterSymbol
                ? access
                    .WithNullableAnnotation(NullableAnnotation.Annotated)
                    .ToDisplayString(TypeFormat)
                : Plain(access);
        var searchesHeld = access.IsReferenceType
            ? MayHoldBoxedValue(access) || _parameterSlots.Length > 0
            : _anyOpenSlot && _slots.Length > 1;
        builder.AppendLine();
        builder.AppendLine(
            $"    /// <summary>{Escaped(Plain(access))} としての case の値の取り出し</summary>"
        );
        builder.AppendLine(
            access.IsReferenceType
                ? "    /// <remarks>値型の case の値の取り出しでの取り出す値の boxing</remarks>"
                : "    /// <remarks>boxing なしの取り出し</remarks>"
        );
        builder.AppendLine("    /// <param name=\"value\">取り出した case の値");
        builder.AppendLine("    /// 型の違う値か値なしのときの既定値</param>");
        builder.AppendLine("    /// <returns>null でない case の値がこの型なら true</returns>");
        builder.AppendLine($"    public bool TryGetValue(out {parameterType} value)");
        builder.AppendLine("    {");
        if (!access.IsReferenceType)
            AppendCheck(builder, $"{Tag} == {SlotTag(SlotOf(access))}", Slot(SlotOf(access)));

        var isDynamic = access.TypeKind == TypeKind.Dynamic;
        if (
            _referenceCases.Length > 0
            && (
                access.IsReferenceType
                || access.TypeKind == TypeKind.TypeParameter
                || _referenceMayHoldValue
            )
        )
        {
            var pattern = isDynamic
                ? "object"
                : access
                    .WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                    .ToDisplayString(PatternFormat);
            AppendCheck(
                builder,
                $"{Reference} is {pattern} held{ReferenceTag}",
                $"held{ReferenceTag}"
            );
        }

        AppendRest(builder, searchesHeld, isDynamic);
        builder.AppendLine("    }");
        return searchesHeld;
    }

    /// <summary>判別子と参照型の case の値で見つからなかったときの文の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="searchesHeld">他の値型の field を helper で調べるか</param>
    /// <param name="isDynamic">取り出す型が dynamic か
    /// 理由: dynamic の out 引数での呼び出しの動的な束縛の回避</param>
    private void AppendRest(StringBuilder builder, bool searchesHeld, bool isDynamic)
    {
        if (!searchesHeld)
        {
            builder.AppendLine($"        value = {Default};");
            builder.AppendLine("        return false;");
        }
        else if (isDynamic)
        {
            builder.AppendLine($"        var found = __TryGetHeld(out {ObjectType} held);");
            builder.AppendLine("        value = held;");
            builder.AppendLine("        return found;");
        }
        else
        {
            builder.AppendLine("        return __TryGetHeld(out value);");
        }
    }

    /// <summary>見つけたら値を渡して true を返す if 文の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="condition">値を見つける条件</param>
    /// <param name="held">渡す値</param>
    private static void AppendCheck(StringBuilder builder, string condition, string held)
    {
        builder.AppendLine($"        if ({condition})");
        builder.AppendLine("        {");
        builder.AppendLine($"            value = {held};");
        builder.AppendLine("            return true;");
        builder.AppendLine("        }");
        builder.AppendLine();
    }

    /// <summary>全ての値型の field を調べる helper の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <remarks>
    /// 型引数を含む型どうしと値型の値の参照型としての取り出しの照合
    /// 型の決まった値型どうしの具体化での JIT による boxing の除去
    /// 値型の値が取り出す型にならない組の boxing の前の判定による除外
    /// </remarks>
    private void AppendHeldSearch(StringBuilder builder)
    {
        builder.AppendLine();
        builder.AppendLine("    /// <summary>値型の case の field の値の型の照合</summary>");
        builder.AppendLine("    /// <param name=\"value\">照合した値");
        builder.AppendLine("    /// 照合しないときの既定値</param>");
        builder.AppendLine(
            "    /// <returns>値型の case の field の値が取り出す型なら true</returns>"
        );
        builder.AppendLine("    private bool __TryGetHeld<__TValue>(out __TValue value)");
        builder.AppendLine("    {");
        builder.AppendLine($"        switch ({Tag})");
        builder.AppendLine("        {");
        for (var slot = 0; slot < _slots.Length; slot++)
        {
            builder.AppendLine($"            case {SlotTag(slot)}:");
            builder.AppendLine($"                return __Match({Slot(slot)}, out value);");
        }

        builder.AppendLine("            default:");
        builder.AppendLine($"                value = {Default};");
        builder.AppendLine("                return false;");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
        AppendMatch(builder);
        AppendHolds(builder);
    }

    /// <summary>保持する値の型を照合する helper の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    private void AppendMatch(StringBuilder builder)
    {
        builder.AppendLine();
        builder.AppendLine("    /// <summary>保持する値の型の照合</summary>");
        builder.AppendLine("    /// <param name=\"held\">保持する case の値</param>");
        builder.AppendLine("    /// <param name=\"value\">照合した値");
        builder.AppendLine("    /// 照合しないときの既定値</param>");
        builder.AppendLine("    /// <returns>case の値が取り出す型なら true</returns>");
        builder.AppendLine(
            "    private static bool __Match<__THeld, __TValue>(__THeld held, out __TValue value)"
        );
        builder.AppendLine("    {");
        builder.AppendLine(
            "        if (__Holds<__THeld, __TValue>.Value && held is __TValue matched)"
        );
        builder.AppendLine("        {");
        builder.AppendLine("            value = matched;");
        builder.AppendLine("            return true;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine($"        value = {Default};");
        builder.AppendLine("        return false;");
        builder.AppendLine("    }");
    }

    /// <summary>保持する型の値が取り出す型の値になりうるかを型ごとに持つ class の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <remarks>値型の値の取り出す型の値への boxing の前の除外</remarks>
    private static void AppendHolds(StringBuilder builder)
    {
        builder.AppendLine();
        builder.AppendLine(
            "    /// <summary>保持する型の値が取り出す型の値になりうるかの型ごとの判定</summary>"
        );
        builder.AppendLine(
            "    /// <remarks>値型の値の取り出す型の値への boxing の前の除外</remarks>"
        );
        builder.AppendLine("    private static class __Holds<__THeld, __TValue>");
        builder.AppendLine("    {");
        builder.AppendLine(
            "        /// <summary>参照型の保持か取り出す型への変換を持つ値型の保持のときの true</summary>"
        );
        builder.AppendLine(
            "        internal static readonly bool Value = !typeof(__THeld).IsValueType ||"
        );
        builder.AppendLine(
            "            typeof(__TValue).IsAssignableFrom(global::System.Nullable.GetUnderlyingType(typeof(__THeld)) ?? typeof(__THeld));"
        );
        builder.AppendLine("    }");
    }
}
