using System.Linq;
using System.Text;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>Comparable の標識が付いた値オブジェクトの順序の source</summary>
internal static partial class ValueObjectClassSource
{
    /// <summary>IComparable の実装と比較の演算子の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と field</param>
    /// <remarks>string の field の序数での比較と他の Comparer の既定での比較
    /// 複数 field の Parse の引数の順の辞書式の比較
    /// null と Parse を経ない default の値の他の値より前の並び</remarks>
    private static void AppendOrdering(StringBuilder builder, ValueObjectTarget target)
    {
        builder.AppendLine();
        builder.AppendLine(
            target.IsComposite
                ? "    /// <summary>field の辞書式の順序の比較</summary>"
                : "    /// <summary>基底値による順序の比較</summary>"
        );
        builder.AppendLine("    /// <param name=\"other\">比べる値</param>");
        builder.AppendLine("    /// <returns>この値が前のときの負");
        builder.AppendLine("    /// 等しいときの 0");
        builder.AppendLine("    /// 後のときの正</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine($"    public int CompareTo({target.SelfOrNull} other)");
        builder.AppendLine("    {");
        if (target.IsStruct)
        {
            builder.AppendLine("        if (!this.typeModelingParsed)");
            builder.AppendLine("            return other.typeModelingParsed ? -1 : 0;");
            builder.AppendLine();
            builder.AppendLine("        if (!other.typeModelingParsed)");
            builder.AppendLine("            return 1;");
        }
        else
        {
            builder.AppendLine("        if (other is null)");
            builder.AppendLine("            return 1;");
        }

        builder.AppendLine();
        var last = target.Fields[target.Fields.Length - 1];
        if (target.IsComposite)
            builder.AppendLine("        int order;");

        foreach (var field in target.Fields.Take(target.Fields.Length - 1))
        {
            builder.AppendLine(
                $"        if ((order = {Compare(field, target.Raw("this", field), target.Raw("other", field))}) != 0)"
            );
            builder.AppendLine("            return order;");
            builder.AppendLine();
        }

        builder.AppendLine(
            $"        return {Compare(last, target.Raw("this", last), target.Raw("other", last))};"
        );
        builder.AppendLine("    }");
        AppendObjectCompareTo(builder, target);
        AppendComparisonOperators(builder, target);
    }

    /// <summary>object との順序の比較の明示的な実装の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と field</param>
    private static void AppendObjectCompareTo(StringBuilder builder, ValueObjectTarget target)
    {
        builder.AppendLine();
        builder.AppendLine("    /// <summary>object との順序の比較</summary>");
        builder.AppendLine("    /// <param name=\"obj\">比べる値</param>");
        builder.AppendLine("    /// <returns>この値が前のときの負");
        builder.AppendLine("    /// 等しいときの 0");
        builder.AppendLine("    /// 後のときと null との比較の正</returns>");
        builder.AppendLine(
            "    /// <exception cref=\"global::System.ArgumentException\">同じ型でない obj</exception>"
        );
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(
            $"    int global::System.IComparable.CompareTo(object{target.Maybe} obj)"
        );
        builder.AppendLine("    {");
        builder.AppendLine("        if (obj is null)");
        builder.AppendLine("            return 1;");
        builder.AppendLine();
        builder.AppendLine($"        if (obj is {target.Self} other)");
        builder.AppendLine("            return this.CompareTo(other);");
        builder.AppendLine();
        builder.AppendLine(
            $"        throw new global::System.ArgumentException(\"同じ型の {target.Type.Name} とだけ比べられる。\", nameof(obj));"
        );
        builder.AppendLine("    }");
    }

    /// <summary>field を比べる式</summary>
    /// <param name="field">比べる field</param>
    /// <param name="left">左の field の式</param>
    /// <param name="right">右の field の式</param>
    /// <returns>string なら序数の比較・他は Comparer の既定の比較の式</returns>
    private static string Compare(ValueObjectField field, string left, string right) =>
        field.IsString
            ? $"string.CompareOrdinal({left}, {right})"
            : $"global::System.Collections.Generic.Comparer<{field.TypeName}>.Default.Compare({left}, {right})";

    /// <summary>比較の演算子の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と field</param>
    /// <remarks>CompareTo と同じ class の null の他の値より前の並び</remarks>
    private static void AppendComparisonOperators(StringBuilder builder, ValueObjectTarget target)
    {
        var operand = target.SelfOrNull;
        (string Symbol, string Meaning, string ClassBody)[] operators =
        [
            ("<", "左が右より前", "left is null ? !(right is null) : left.CompareTo(right) < 0"),
            ("<=", "左が右より前か等しい", "left is null || left.CompareTo(right) <= 0"),
            (">", "左が右より後", "!(left is null) && left.CompareTo(right) > 0"),
            (
                ">=",
                "左が右より後か等しい",
                "left is null ? right is null : left.CompareTo(right) >= 0"
            ),
        ];
        foreach (var (symbol, meaning, classBody) in operators)
        {
            builder.AppendLine();
            builder.AppendLine(
                $"    /// <summary>{(target.IsComposite ? "field の辞書式の順序" : "基底値")}による比較の演算子 {symbol.Replace("<", "&lt;").Replace(">", "&gt;")}</summary>"
            );
            builder.AppendLine("    /// <param name=\"left\">左の値</param>");
            builder.AppendLine("    /// <param name=\"right\">右の値</param>");
            builder.AppendLine($"    /// <returns>{meaning}なら true</returns>");
            builder.AppendLine(ValueObjectTarget.Generated);
            var body = target.IsStruct ? $"left.CompareTo(right) {symbol} 0" : classBody;
            builder.AppendLine(
                $"    public static bool operator {symbol}({operand} left, {operand} right) => {body};"
            );
        }
    }
}
