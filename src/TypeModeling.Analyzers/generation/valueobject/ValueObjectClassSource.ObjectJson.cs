using System.Linq;
using System.Text;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>複数 field の値オブジェクトを field の object として読み書きする converter の source</summary>
internal static partial class ValueObjectClassSource
{
    /// <summary>field を property に持つ JSON の object を Parse に通して読み書く入れ子の converter の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">複数 field の値オブジェクトの型と field</param>
    /// <remarks>property の名前の options の PropertyNamingPolicy での変換と PropertyNameCaseInsensitive に従う照合
    /// object でない JSON・重複・未知・欠けた property・null を受け取れない field の null での JsonException
    /// field の値の中の入れ子までの同じ object の重複した項目名での JsonException</remarks>
    private static void AppendObjectJson(StringBuilder builder, ValueObjectTarget target)
    {
        builder.AppendLine();
        builder.AppendLine(
            $"    /// <summary>{target.Type.Name} を field の object の JSON として読み書きする converter</summary>"
        );
        builder.AppendLine(ValueObjectTarget.Generated);
        builder.AppendLine(
            $"    public sealed class {JsonConverterName} : {Json}.Serialization.JsonConverter<{target.Self}>"
        );
        builder.AppendLine("    {");
        AppendObjectRead(builder, target);
        AppendObjectWrite(builder, target);
        AppendTypeInfo(builder);
        builder.AppendLine("    }");
    }

    /// <summary>field の object の JSON を Parse に通して読む Read の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">複数 field の値オブジェクトの型と field</param>
    private static void AppendObjectRead(StringBuilder builder, ValueObjectTarget target)
    {
        var fields = target.Fields;
        builder.AppendLine(
            "        /// <summary>field の object の JSON を Parse に通した値の読み出し</summary>"
        );
        builder.AppendLine("        /// <param name=\"reader\">JSON の読み手</param>");
        builder.AppendLine("        /// <param name=\"typeToConvert\">読む型</param>");
        builder.AppendLine("        /// <param name=\"options\">serializer の設定</param>");
        builder.AppendLine("        /// <returns>Parse を通った値</returns>");
        builder.AppendLine(
            $"        /// <exception cref=\"{Json}.JsonException\">object でない JSON"
        );
        builder.AppendLine("        /// 重複した property と未知の property と欠けた property");
        builder.AppendLine("        /// null を受け取れない field への null");
        builder.AppendLine("        /// field の値の中の同じ object の重複した項目名");
        builder.AppendLine("        /// Parse で失敗する field の組み合わせ</exception>");
        builder.AppendLine("    " + ValueObjectTarget.Generated);
        builder.AppendLine(
            $"        public override {target.Self} Read(ref {Json}.Utf8JsonReader reader, global::System.Type typeToConvert, {Json}.JsonSerializerOptions options)"
        );
        builder.AppendLine("        {");
        builder.AppendLine(
            $"            if (reader.TokenType != {Json}.JsonTokenType.StartObject)"
        );
        builder.AppendLine(
            $"                throw new {Json}.JsonException(\"{target.Type.Name} の JSON は object でなければならない。\");"
        );
        builder.AppendLine();
        builder.AppendLine(RejectDuplicates);
        builder.AppendLine(
            "            var comparison = options.PropertyNameCaseInsensitive ? global::System.StringComparison.OrdinalIgnoreCase : global::System.StringComparison.Ordinal;"
        );
        for (var index = 0; index < fields.Length; index++)
        {
            builder.AppendLine(
                $"            var name{index} = PropertyName(\"{fields[index].Name}\", options);"
            );
            builder.AppendLine(
                $"            var field{index} = default({fields[index].TypeName});"
            );
            builder.AppendLine($"            var has{index} = false;");
        }

        AppendObjectProperties(builder, target);
        builder.AppendLine();
        AppendObjectParse(builder, target);
        builder.AppendLine("        }");
    }

    /// <summary>欠けた property の拒否と読んだ field の Parse の文の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">複数 field の値オブジェクトの型と field</param>
    private static void AppendObjectParse(StringBuilder builder, ValueObjectTarget target)
    {
        var typeName = target.Type.Name;
        var count = target.Fields.Length;
        for (var index = 0; index < count; index++)
        {
            builder.AppendLine($"            if (!has{index})");
            builder.AppendLine(
                $"                throw new {Json}.JsonException($\"{typeName} の JSON に property {{name{index}}} が無い。\");"
            );
            builder.AppendLine();
        }

        var arguments = string.Join(
            ", ",
            Enumerable.Range(0, count).Select(static index => $"field{index}")
        );
        builder.AppendLine(
            $"            if ({target.Self}.Parse({arguments}).IsFailed(out var failed, out var value))"
        );
        builder.AppendLine(
            $"                throw new {Json}.JsonException($\"JSON の object は {typeName} の Parse を通らない: {{failed.Failure}}\");"
        );
        builder.AppendLine();
        builder.AppendLine("            return value;");
    }

    /// <summary>object の property を名前で field に振り分けて読む繰り返しの追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">複数 field の値オブジェクトの型と field</param>
    private static void AppendObjectProperties(StringBuilder builder, ValueObjectTarget target)
    {
        var typeName = target.Type.Name;
        var fields = target.Fields;
        builder.AppendLine(
            $"            while (reader.Read() && reader.TokenType == {Json}.JsonTokenType.PropertyName)"
        );
        builder.AppendLine("            {");
        builder.AppendLine("                var name = reader.GetString();");
        builder.AppendLine("                reader.Read();");
        for (var index = 0; index < fields.Length; index++)
        {
            var field = fields[index];
            builder.AppendLine(
                $"                {(index == 0 ? "if" : "else if")} (string.Equals(name, name{index}, comparison))"
            );
            builder.AppendLine("                {");
            builder.AppendLine($"                    if (has{index})");
            builder.AppendLine(
                $"                        throw new {Json}.JsonException($\"{typeName} の JSON に property {{name{index}}} が重複している。\");"
            );
            builder.AppendLine();
            builder.AppendLine(
                $"                    field{index} = {Json}.JsonSerializer.Deserialize(ref reader, {TypeInfoName}<{field.TypeName}>(options));"
            );
            if (!field.AcceptsNull && !field.Type.IsValueType)
            {
                builder.AppendLine($"                    if (field{index} is null)");
                builder.AppendLine(
                    $"                        throw new {Json}.JsonException($\"JSON の null は {typeName} の {{name{index}}} にならない。\");"
                );
                builder.AppendLine();
            }

            builder.AppendLine($"                    has{index} = true;");
            builder.AppendLine("                }");
        }

        builder.AppendLine("                else");
        builder.AppendLine(
            $"                    throw new {Json}.JsonException($\"{typeName} の JSON に未知の property {{name}} がある。\");"
        );
        builder.AppendLine("            }");
    }

    /// <summary>field を property に持つ object の書き出しと property の名前の変換の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="target">複数 field の値オブジェクトの型と field</param>
    private static void AppendObjectWrite(StringBuilder builder, ValueObjectTarget target)
    {
        var self = target.Self;
        builder.AppendLine();
        builder.AppendLine("        /// <summary>field の object の JSON の書き出し</summary>");
        builder.AppendLine("        /// <param name=\"writer\">JSON の書き手</param>");
        builder.AppendLine("        /// <param name=\"value\">書く値</param>");
        builder.AppendLine("        /// <param name=\"options\">serializer の設定</param>");
        builder.AppendLine("    " + ValueObjectTarget.Generated);
        builder.AppendLine(
            $"        public override void Write({Json}.Utf8JsonWriter writer, {self} value, {Json}.JsonSerializerOptions options)"
        );
        builder.AppendLine("        {");
        builder.AppendLine("            writer.WriteStartObject();");
        foreach (var field in target.Fields)
        {
            builder.AppendLine(
                $"            writer.WritePropertyName(PropertyName(\"{field.Name}\", options));"
            );
            builder.AppendLine(
                $"            {Json}.JsonSerializer.Serialize(writer, value.{field.Name}, {TypeInfoName}<{field.TypeName}>(options));"
            );
        }

        builder.AppendLine("            writer.WriteEndObject();");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine(
            "        /// <summary>options の命名の方針を通した property の名前</summary>"
        );
        builder.AppendLine("        /// <param name=\"name\">field の property の名前</param>");
        builder.AppendLine("        /// <param name=\"options\">serializer の設定</param>");
        builder.AppendLine(
            "        /// <returns>PropertyNamingPolicy が無ければ名前そのまま</returns>"
        );
        builder.AppendLine("    " + ValueObjectTarget.Generated);
        builder.AppendLine(
            $"        private static string PropertyName(string name, {Json}.JsonSerializerOptions options) =>"
        );
        builder.AppendLine(
            "            options.PropertyNamingPolicy is null ? name : options.PropertyNamingPolicy.ConvertName(name);"
        );
    }
}
