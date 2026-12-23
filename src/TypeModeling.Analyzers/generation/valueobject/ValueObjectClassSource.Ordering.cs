using System.Text;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>Comparable の標識が付いた値オブジェクトの順序の source</summary>
internal static partial class ValueObjectClassSource
{
    /// <summary>IComparable の実装と比較の演算子の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と基底値</param>
    /// <remarks>string の基底値は序数で、他は Comparer の既定で比べる。null と Parse を経ない default の値は他の値より前に並ぶ</remarks>
    private static void AppendOrdering(StringBuilder builder, ValueObjectTarget target)
    {
        var self = target.Self;
        builder.AppendLine();
        builder.AppendLine("    /// <summary>基底値による順序の比較</summary>");
        builder.AppendLine("    /// <param name=\"other\">比べる値</param>");
        builder.AppendLine("    /// <returns>この値が前なら負、等しければ 0、後なら正</returns>");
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
        builder.AppendLine($"        return {Compare(target, target.Raw("this"), target.Raw("other"))};");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    /// <summary>object との順序の比較</summary>");
        builder.AppendLine("    /// <param name=\"obj\">比べる値</param>");
        builder.AppendLine("    /// <returns>この値が前なら負、等しければ 0、後なら正。null より後に並ぶ</returns>");
        builder.AppendLine("    /// <exception cref=\"global::System.ArgumentException\">obj が同じ型でない</exception>");
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine($"    int global::System.IComparable.CompareTo(object{target.Maybe} obj)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (obj is null)");
        builder.AppendLine("            return 1;");
        builder.AppendLine();
        builder.AppendLine($"        if (obj is {self} other)");
        builder.AppendLine("            return this.CompareTo(other);");
        builder.AppendLine();
        builder.AppendLine($"        throw new global::System.ArgumentException(\"同じ型の {target.Type.Name} とだけ比べられる。\", nameof(obj));");
        builder.AppendLine("    }");
        AppendComparisonOperators(builder, target);
    }

    /// <summary>基底値を比べる式</summary>
    /// <param name="target">値オブジェクトの型と基底値</param>
    /// <param name="left">左の基底値の式</param>
    /// <param name="right">右の基底値の式</param>
    /// <returns>string なら序数の比較、他は Comparer の既定の比較の式</returns>
    private static string Compare(ValueObjectTarget target, string left, string right) =>
        target.UnderlyingIsString
            ? $"string.CompareOrdinal({left}, {right})"
            : $"global::System.Collections.Generic.Comparer<{target.UnderlyingName}>.Default.Compare({left}, {right})";

    /// <summary>比較の演算子の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と基底値</param>
    /// <remarks>class の null は CompareTo と同じく他の値より前に並ぶ</remarks>
    private static void AppendComparisonOperators(StringBuilder builder, ValueObjectTarget target)
    {
        var operand = target.SelfOrNull;
        (string Symbol, string Meaning, string ClassBody)[] operators =
        [
            ("<", "左が右より前", "left is null ? !(right is null) : left.CompareTo(right) < 0"),
            ("<=", "左が右より前か等しい", "left is null || left.CompareTo(right) <= 0"),
            (">", "左が右より後", "!(left is null) && left.CompareTo(right) > 0"),
            (">=", "左が右より後か等しい", "left is null ? right is null : left.CompareTo(right) >= 0"),
        ];
        foreach (var (symbol, meaning, classBody) in operators)
        {
            builder.AppendLine();
            builder.AppendLine($"    /// <summary>基底値による比較の演算子 {symbol.Replace("<", "&lt;").Replace(">", "&gt;")}</summary>");
            builder.AppendLine("    /// <param name=\"left\">左の値</param>");
            builder.AppendLine("    /// <param name=\"right\">右の値</param>");
            builder.AppendLine($"    /// <returns>{meaning}なら true</returns>");
            builder.AppendLine(ValueObjectTarget.Generated);
            var body = target.IsStruct ? $"left.CompareTo(right) {symbol} 0" : classBody;
            builder.AppendLine($"    public static bool operator {symbol}({operand} left, {operand} right) => {body};");
        }
    }
}
