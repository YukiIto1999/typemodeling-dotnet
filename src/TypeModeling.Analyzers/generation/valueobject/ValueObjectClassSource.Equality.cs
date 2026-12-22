using System.Text;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>値オブジェクトの等価と文字列の表現の source</summary>
internal static partial class ValueObjectClassSource
{
    /// <summary>IEquatable の実装、object の Equals と GetHashCode、等価の演算子、ToString の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と基底値</param>
    /// <remarks>基底値は EqualityComparer の既定で比べる。struct は parse 済みの印も比べるので、default の値は Parse を経た値と等しくない</remarks>
    private static void AppendEquality(StringBuilder builder, ValueObjectTarget target)
    {
        var self = target.Self;
        var comparer = $"global::System.Collections.Generic.EqualityComparer<{target.UnderlyingName}>.Default";
        builder.AppendLine();
        builder.AppendLine("    /// <summary>基底値による等価の判定</summary>");
        builder.AppendLine("    /// <param name=\"other\">比べる値</param>");
        builder.AppendLine("    /// <returns>基底値が等しければ true</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        if (target.IsStruct)
        {
            builder.AppendLine($"    public bool Equals({self} other) =>");
            builder.AppendLine($"        this.typeModelingParsed == other.typeModelingParsed && {comparer}.Equals(this.typeModelingValue, other.typeModelingValue);");
        }
        else
        {
            builder.AppendLine($"    public bool Equals({target.SelfOrNull} other) =>");
            builder.AppendLine($"        !(other is null) && (global::System.Object.ReferenceEquals(this, other) || {comparer}.Equals(this.Value, other.Value));");
        }

        builder.AppendLine();
        builder.AppendLine("    /// <summary>基底値による object との等価の判定</summary>");
        builder.AppendLine("    /// <param name=\"obj\">比べる値</param>");
        builder.AppendLine("    /// <returns>同じ型で基底値が等しければ true</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(target.IsStruct
            ? $"    public override bool Equals(object{target.Maybe} obj) => obj is {self} other && this.Equals(other);"
            : $"    public override bool Equals(object{target.Maybe} obj) => this.Equals(obj as {self});");
        builder.AppendLine();
        builder.AppendLine("    /// <summary>基底値の hash</summary>");
        builder.AppendLine("    /// <returns>基底値の hash</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(target.IsStruct
            ? $"    public override int GetHashCode() => this.typeModelingParsed ? {comparer}.GetHashCode(this.typeModelingValue) : 0;"
            : $"    public override int GetHashCode() => {comparer}.GetHashCode(this.Value);");
        AppendEqualityOperators(builder, target);
        if (!target.DeclaresToString)
            AppendToString(builder, target);
    }

    /// <summary>等価の演算子の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と基底値</param>
    private static void AppendEqualityOperators(StringBuilder builder, ValueObjectTarget target)
    {
        var operand = target.SelfOrNull;
        builder.AppendLine();
        builder.AppendLine("    /// <summary>基底値による等価の演算子</summary>");
        builder.AppendLine("    /// <param name=\"left\">左の値</param>");
        builder.AppendLine("    /// <param name=\"right\">右の値</param>");
        builder.AppendLine("    /// <returns>基底値が等しければ true</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(target.IsStruct
            ? $"    public static bool operator ==({operand} left, {operand} right) => left.Equals(right);"
            : $"    public static bool operator ==({operand} left, {operand} right) => left is null ? right is null : left.Equals(right);");
        builder.AppendLine();
        builder.AppendLine("    /// <summary>基底値による不等の演算子</summary>");
        builder.AppendLine("    /// <param name=\"left\">左の値</param>");
        builder.AppendLine("    /// <param name=\"right\">右の値</param>");
        builder.AppendLine("    /// <returns>基底値が等しくなければ true</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine($"    public static bool operator !=({operand} left, {operand} right) => !(left == right);");
    }

    /// <summary>基底値の文字列の表現を返す ToString の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と基底値</param>
    /// <remarks>利用者が引数なしの ToString を宣言していれば呼ばれない。null と default の値は空文字列</remarks>
    private static void AppendToString(StringBuilder builder, ValueObjectTarget target)
    {
        var value = target.IsStruct ? "this.typeModelingValue" : "this.Value";
        var text = target.Underlying.IsValueType ? $"{value}.ToString()" : $"({value}?.ToString() ?? string.Empty)";
        builder.AppendLine();
        builder.AppendLine("    /// <summary>基底値の文字列の表現</summary>");
        builder.AppendLine("    /// <returns>基底値の ToString の結果</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(target.IsStruct
            ? $"    public override string ToString() => this.typeModelingParsed ? {text} : string.Empty;"
            : $"    public override string ToString() => {text};");
    }
}
