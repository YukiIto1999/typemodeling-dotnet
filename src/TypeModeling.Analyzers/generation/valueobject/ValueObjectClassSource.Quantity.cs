using System.Text;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>Quantity の標識が付いた値オブジェクトの単位の演算の source</summary>
internal static partial class ValueObjectClassSource
{
    /// <summary>同じ単位の加減・無次元の数との乗除・同じ単位どうしの商の演算子の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">数の型の基底値を持つ値オブジェクトの型</param>
    /// <remarks>F# の単位の付いた数の演算に当たる演算
    /// 演算の checked での実行
    /// 桁あふれでの OverflowException・結果が Parse を通らないときの ArithmeticException</remarks>
    private static void AppendQuantity(StringBuilder builder, ValueObjectTarget target)
    {
        var self = target.Self;
        var number = target.UnderlyingName;
        (string Signature, string Expression, string Summary)[] operators =
        [
            (
                $"{self} operator +({self} left, {self} right)",
                "left.Value + right.Value",
                "同じ単位の和"
            ),
            (
                $"{self} operator -({self} left, {self} right)",
                "left.Value - right.Value",
                "同じ単位の差"
            ),
            (
                $"{self} operator *({self} left, {number} right)",
                "left.Value * right",
                "無次元の数との積"
            ),
            (
                $"{self} operator *({number} left, {self} right)",
                "left * right.Value",
                "無次元の数との積"
            ),
            (
                $"{self} operator /({self} left, {number} right)",
                "left.Value / right",
                "無次元の数による商"
            ),
        ];
        foreach (var (signature, expression, summary) in operators)
        {
            AppendOperatorDocumentation(builder, summary, "結果を Parse に通した値");
            builder.AppendLine(
                $"    public static {signature} => typeModelingQuantity(checked(({number})({expression})));"
            );
        }

        AppendOperatorDocumentation(builder, "同じ単位どうしの商", "単位を持たない数");
        builder.AppendLine(
            $"    public static {number} operator /({self} left, {self} right) => checked(({number})(left.Value / right.Value));"
        );
        builder.AppendLine();
        builder.AppendLine("    /// <summary>演算の結果の Parse による検証</summary>");
        builder.AppendLine("    /// <param name=\"value\">演算の結果の基底値</param>");
        builder.AppendLine("    /// <returns>Parse を通った値</returns>");
        builder.AppendLine(
            "    /// <exception cref=\"global::System.ArithmeticException\">Parse で失敗する演算の結果</exception>"
        );
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine($"    private static {self} typeModelingQuantity({number} value)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (Parse(value).IsFailed(out var failed, out var result))");
        builder.AppendLine(
            $"            throw new global::System.ArithmeticException($\"演算の結果 {{value}} は {target.Type.Name} の Parse を通らない: {{failed.Failure}}\");"
        );
        builder.AppendLine();
        builder.AppendLine("        return result;");
        builder.AppendLine("    }");
    }

    /// <summary>単位の演算子の文書の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="summary">演算の説明</param>
    /// <param name="returns">返す値の説明</param>
    private static void AppendOperatorDocumentation(
        StringBuilder builder,
        string summary,
        string returns
    )
    {
        builder.AppendLine();
        builder.AppendLine($"    /// <summary>{summary}</summary>");
        builder.AppendLine("    /// <param name=\"left\">左の値</param>");
        builder.AppendLine("    /// <param name=\"right\">右の値</param>");
        builder.AppendLine($"    /// <returns>{returns}</returns>");
        builder.AppendLine(
            "    /// <exception cref=\"global::System.OverflowException\">基底値の型の範囲を超える演算の結果</exception>"
        );
        builder.AppendLine(ValueObjectTarget.Generated);
    }
}
