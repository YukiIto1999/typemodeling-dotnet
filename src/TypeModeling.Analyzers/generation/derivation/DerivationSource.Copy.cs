using System.Linq;
using Microsoft.CodeAnalysis;
using static TypeModeling.Analyzers.Generation.PartialDeclaration;

namespace TypeModeling.Analyzers.Generation.Derivation;

/// <summary>record に当たる表示と名前を挙げた property だけを変える複製</summary>
internal sealed partial class DerivationSource
{
    /// <summary>get だけの property を持つ class に限った複製のコンストラクタの追加</summary>
    private void AppendRecordMembers(IFieldSymbol[] fields)
    {
        if (type.GetMembers("ToString").IsEmpty)
            AppendToString();

        var updates = fields
            .Where(field =>
                field.AssociatedSymbol
                    is IPropertySymbol
                    {
                        DeclaredAccessibility: not Accessibility.Private,
                        GetMethod: not null,
                        SetMethod: null,
                    } property
                && type.GetMembers("With" + property.Name).IsEmpty
            )
            .ToArray();
        if (updates.Length == 0)
            return;

        var marker = "__WithMarker";
        var suffix = 0;
        while (!type.GetMembers(marker).IsEmpty)
            marker = $"__WithMarker{++suffix}";
        Member($"private struct {marker} {{ }}");
        var constructor = Escape(type.Name);
        if (type.InstanceConstructors.Any(method => method.IsImplicitlyDeclared))
            Member($"public {constructor}() {{ }}");

        var parameters = string.Join(
            ", ",
            fields.Select((field, index) => $"{Display(field.Type)} arg{index}")
        );
        Member($"private {constructor}({marker} marker, {parameters})");
        _source.AppendLine("    {");
        for (var index = 0; index < fields.Length; index++)
            _source.AppendLine($"        this.{FieldName(fields[index])} = arg{index};");
        _source.AppendLine("    }");

        foreach (var updated in updates)
        {
            var arguments = string.Join(
                ", ",
                fields.Select(field =>
                    SymbolEqualityComparer.Default.Equals(field, updated)
                        ? "value"
                        : "this." + FieldName(field)
                )
            );
            var property = updated.AssociatedSymbol!;
            var access =
                property.DeclaredAccessibility == Accessibility.Public ? "public" : "internal";
            Member(
                $"{access} {_self} With{property.Name}({Display(updated.Type)} value) => new {_self}(default({marker}), {arguments});"
            );
        }
    }

    /// <summary>record と同じ公開の field と読み取れる公開の property だけの表示</summary>
    private void AppendToString()
    {
        var printable = type.GetMembers()
            .Where(member =>
                !member.IsStatic
                && member.DeclaredAccessibility == Accessibility.Public
                && member
                    is IFieldSymbol
                        or IPropertySymbol
                        {
                            IsIndexer: false,
                            GetMethod.DeclaredAccessibility: Accessibility.Public
                        }
            );
        Member("public override string ToString()");
        _source.AppendLine("    {");
        _source.AppendLine(
            $"        var text = new global::System.Text.StringBuilder(\"{type.Name} {{ \");"
        );
        var separator = "";
        foreach (var name in printable.Select(member => member.Name))
        {
            _source.AppendLine(
                $"        text.Append(\"{separator}{name} = \").Append(this.{Escape(name)});"
            );
            separator = ", ";
        }
        var suffix = separator.Length == 0 ? "}" : " }";
        _source
            .AppendLine($"        return text.Append(\"{suffix}\").ToString();")
            .AppendLine("    }");
    }
}
