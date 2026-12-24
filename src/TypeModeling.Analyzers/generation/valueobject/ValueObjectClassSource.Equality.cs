using System.Linq;
using System.Text;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>値オブジェクトの等価と文字列の表現の source</summary>
internal static partial class ValueObjectClassSource
{
    /// <summary>IEquatable の実装・object の Equals と GetHashCode・等価の演算子・ToString の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と field</param>
    /// <remarks>field の EqualityComparer の既定での比較
    /// struct での parse 済みの印の比較
    /// そのための default の値と Parse を経た値の非等価</remarks>
    private static void AppendEquality(StringBuilder builder, ValueObjectTarget target)
    {
        var self = target.Self;
        var fields = string.Join(
            " && ",
            target.Fields.Select(field =>
                $"{Comparer(field)}.Equals({target.Raw("this", field)}, {target.Raw("other", field)})"
            )
        );
        var subject = target.IsComposite ? "各 field " : "基底値";
        builder.AppendLine();
        builder.AppendLine($"    /// <summary>{subject}による等価の判定</summary>");
        builder.AppendLine("    /// <param name=\"other\">比べる値</param>");
        builder.AppendLine($"    /// <returns>{subject}が等しければ true</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        if (target.IsStruct)
        {
            builder.AppendLine($"    public bool Equals({self} other) =>");
            builder.AppendLine(
                $"        this.typeModelingParsed == other.typeModelingParsed && {fields};"
            );
        }
        else
        {
            builder.AppendLine($"    public bool Equals({target.SelfOrNull} other) =>");
            builder.AppendLine(
                $"        !(other is null) && (global::System.Object.ReferenceEquals(this, other) || {fields});"
            );
        }

        builder.AppendLine();
        builder.AppendLine($"    /// <summary>{subject}による object との等価の判定</summary>");
        builder.AppendLine("    /// <param name=\"obj\">比べる値</param>");
        builder.AppendLine($"    /// <returns>同じ型で{subject}が等しければ true</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(
            target.IsStruct
                ? $"    public override bool Equals(object{target.Maybe} obj) => obj is {self} other && this.Equals(other);"
                : $"    public override bool Equals(object{target.Maybe} obj) => this.Equals(obj as {self});"
        );
        AppendHashCode(builder, target);
        AppendEqualityOperators(builder, target);
        if (!target.DeclaresToString)
            AppendToString(builder, target);
    }

    /// <summary>field の型の EqualityComparer の既定の式</summary>
    /// <param name="field">比べる field</param>
    /// <returns>EqualityComparer&lt;T&gt;.Default の式</returns>
    private static string Comparer(ValueObjectField field) =>
        $"global::System.Collections.Generic.EqualityComparer<{field.TypeName}>.Default";

    /// <summary>Equals と揃う GetHashCode の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と field</param>
    /// <remarks>複数 field での field の hash の 17 と 31 による畳み込み
    /// struct の default の値は 0</remarks>
    private static void AppendHashCode(StringBuilder builder, ValueObjectTarget target)
    {
        builder.AppendLine();
        if (!target.IsComposite)
        {
            var field = target.Fields[0];
            var hash = $"{Comparer(field)}.GetHashCode({target.Raw("this", field)})";
            builder.AppendLine("    /// <summary>基底値の hash</summary>");
            builder.AppendLine("    /// <returns>基底値の hash</returns>");
            builder.AppendLine(ValueObjectTarget.Generated);
            builder.AppendLine(
                target.IsStruct
                    ? $"    public override int GetHashCode() => this.typeModelingParsed ? {hash} : 0;"
                    : $"    public override int GetHashCode() => {hash};"
            );
            return;
        }

        builder.AppendLine("    /// <summary>field の hash を畳んだ hash</summary>");
        builder.AppendLine(
            "    /// <returns>field の hash を Parse の引数の順に畳んだ値</returns>"
        );
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine("    public override int GetHashCode()");
        builder.AppendLine("    {");
        if (target.IsStruct)
        {
            builder.AppendLine("        if (!this.typeModelingParsed)");
            builder.AppendLine("            return 0;");
            builder.AppendLine();
        }

        builder.AppendLine("        unchecked");
        builder.AppendLine("        {");
        builder.AppendLine("            var hash = 17;");
        foreach (var field in target.Fields)
            builder.AppendLine(
                $"            hash = hash * 31 + {Comparer(field)}.GetHashCode({target.Raw("this", field)});"
            );

        builder.AppendLine("            return hash;");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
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
        builder.AppendLine(
            target.IsStruct
                ? $"    public static bool operator ==({operand} left, {operand} right) => left.Equals(right);"
                : $"    public static bool operator ==({operand} left, {operand} right) => left is null ? right is null : left.Equals(right);"
        );
        builder.AppendLine();
        builder.AppendLine("    /// <summary>基底値による不等の演算子</summary>");
        builder.AppendLine("    /// <param name=\"left\">左の値</param>");
        builder.AppendLine("    /// <param name=\"right\">右の値</param>");
        builder.AppendLine("    /// <returns>基底値が等しくなければ true</returns>");
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(
            $"    public static bool operator !=({operand} left, {operand} right) => !(left == right);"
        );
    }

    /// <summary>field の文字列の表現を返す ToString の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と field</param>
    /// <remarks>利用者が引数なしの ToString を宣言したときの不使用
    /// 基底値一つの形は基底値の ToString・複数 field の形は record と同じ Range { Low = 1, High = 2 } の形
    /// null の field は空文字列・struct の default の値は空文字列</remarks>
    private static void AppendToString(StringBuilder builder, ValueObjectTarget target)
    {
        string Text(ValueObjectField field)
        {
            var value = target.Raw("this", field);
            return field.Type.IsValueType
                ? $"{value}.ToString()"
                : $"({value}?.ToString() ?? string.Empty)";
        }

        var text = target.IsComposite
            ? $"\"{target.Type.Name} {{ \" + "
                + string.Join(
                    " + \", \" + ",
                    target.Fields.Select(field => $"\"{field.Name} = \" + {Text(field)}")
                )
                + " + \" }\""
            : Text(target.Fields[0]);
        builder.AppendLine();
        builder.AppendLine(
            target.IsComposite
                ? "    /// <summary>field の名前と文字列の表現を並べた表現</summary>"
                : "    /// <summary>基底値の文字列の表現</summary>"
        );
        builder.AppendLine(
            target.IsComposite
                ? "    /// <returns>型の名前と field の名前と値を並べた文字列</returns>"
                : "    /// <returns>基底値の ToString の結果</returns>"
        );
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(
            target.IsStruct
                ? $"    public override string ToString() => this.typeModelingParsed ? {text} : string.Empty;"
                : $"    public override string ToString() => {text};"
        );
    }
}
