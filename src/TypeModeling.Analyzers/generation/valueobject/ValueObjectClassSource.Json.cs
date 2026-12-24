using System.Text;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>値オブジェクトを基底値の JSON か field の object として読み書きする converter の source</summary>
internal static partial class ValueObjectClassSource
{
    /// <summary>生成する入れ子の converter の型の名前</summary>
    private const string JsonConverterName = "ValueObjectJsonConverter";

    /// <summary>System.Text.Json の名前空間の完全修飾の名前</summary>
    private const string Json = "global::System.Text.Json";

    /// <summary>読む値の中の同じ object の重複した項目名を拒む文</summary>
    private const string RejectDuplicates =
        "            global::TypeModeling.Domain.JsonDuplicateProperties.Reject(reader);";

    /// <summary>基底値の JSON を Parse に通して読み基底値を書く入れ子の converter の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と基底値</param>
    /// <remarks>検証を通らない JSON の JsonException
    /// 理由: Parse を経る読み
    /// 基底値の中の入れ子までの同じ object の重複した項目名での JsonException</remarks>
    private static void AppendJson(StringBuilder builder, ValueObjectTarget target)
    {
        if (target.IsComposite)
        {
            AppendObjectJson(builder, target);
            return;
        }

        var self = target.Self;
        builder.AppendLine();
        builder.AppendLine(
            $"    /// <summary>{target.Type.Name} を基底値の JSON として読み書きする converter</summary>"
        );
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(
            $"    public sealed class {JsonConverterName} : {Json}.Serialization.JsonConverter<{self}>"
        );
        builder.AppendLine("    {");
        AppendScalarRead(builder, target);
        builder.AppendLine();
        builder.AppendLine("        /// <summary>基底値の JSON の書き出し</summary>");
        builder.AppendLine("        /// <param name=\"writer\">JSON の書き手</param>");
        builder.AppendLine("        /// <param name=\"value\">書く値</param>");
        builder.AppendLine("        /// <param name=\"options\">serializer の設定</param>");
        builder.AppendLine("    " + ValueObjectTarget.Generated);
        builder.AppendLine(
            $"        public override void Write({Json}.Utf8JsonWriter writer, {self} value, {Json}.JsonSerializerOptions options) =>"
        );
        builder.AppendLine(
            $"            {Json}.JsonSerializer.Serialize(writer, value.Value, options);"
        );
        builder.AppendLine("    }");
    }

    /// <summary>基底値の JSON を Parse に通して読む Read の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">値オブジェクトの型と基底値</param>
    private static void AppendScalarRead(StringBuilder builder, ValueObjectTarget target)
    {
        var self = target.Self;
        builder.AppendLine(
            "        /// <summary>基底値の JSON を Parse に通した値の読み出し</summary>"
        );
        builder.AppendLine("        /// <param name=\"reader\">JSON の読み手</param>");
        builder.AppendLine("        /// <param name=\"typeToConvert\">読む型</param>");
        builder.AppendLine("        /// <param name=\"options\">serializer の設定</param>");
        builder.AppendLine("        /// <returns>Parse を通った値</returns>");
        builder.AppendLine($"        /// <exception cref=\"{Json}.JsonException\">null の基底値");
        builder.AppendLine("        /// Parse で失敗する基底値");
        builder.AppendLine("        /// 基底値の中の同じ object の重複した項目名</exception>");
        builder.AppendLine("    " + ValueObjectTarget.Generated);
        builder.AppendLine(
            $"        public override {self} Read(ref {Json}.Utf8JsonReader reader, global::System.Type typeToConvert, {Json}.JsonSerializerOptions options)"
        );
        builder.AppendLine("        {");
        builder.AppendLine(RejectDuplicates);
        builder.AppendLine(
            $"            var raw = {Json}.JsonSerializer.Deserialize<{target.UnderlyingName}>(ref reader, options);"
        );
        if (!target.Fields[0].Type.IsValueType)
        {
            builder.AppendLine("            if (raw is null)");
            builder.AppendLine(
                $"                throw new {Json}.JsonException(\"JSON の null は {target.Type.Name} の基底値にならない。\");"
            );
            builder.AppendLine();
        }

        builder.AppendLine(
            $"            if ({self}.Parse(raw).IsFailed(out var failed, out var value))"
        );
        builder.AppendLine(
            $"                throw new {Json}.JsonException($\"JSON の値 {{raw}} は {target.Type.Name} の Parse を通らない: {{failed.Failure}}\");"
        );
        builder.AppendLine();
        builder.AppendLine("            return value;");
        builder.AppendLine("        }");
    }
}
