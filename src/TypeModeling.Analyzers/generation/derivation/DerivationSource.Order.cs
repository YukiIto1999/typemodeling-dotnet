using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using TypeModeling.Analyzers.Facts;
using static TypeModeling.Analyzers.Facts.Derivation;

namespace TypeModeling.Analyzers.Generation.Derivation;

/// <summary>型付きの比較を非 generic の比較と演算子からも使う順序の導出</summary>
internal sealed partial class DerivationSource
{
    /// <summary>順序の入口と演算子の生成</summary>
    private void AppendOrder()
    {
        if (!Implements(type, "CompareTo", type))
        {
            Member($"public int CompareTo({_operand} other)");
            _source.AppendLine("    {");
            if (type.IsReferenceType)
                _source.AppendLine("        if (other is null) return 1;");
            if (UnionTypeSet.IsUnion(type))
                AppendUnionOrder();
            else if (ClosedTypeSet.IsClosedClass(type))
                AppendClosedOrder();
            else
                AppendComparisons(Fields(type), "this", "other");
            _source.AppendLine("        return 0;").AppendLine("    }");
        }
        if (!Implements(type, "CompareTo", compilation.GetSpecialType(SpecialType.System_Object)))
        {
            Member($"public int CompareTo(object{_nullable} obj)");
            _source.AppendLine("    {");
            _source.AppendLine("        if (obj is null) return 1;");
            _source.AppendLine($"        if (obj is {_self} other) return CompareTo(other);");
            _source.AppendLine(
                "        throw new global::System.ArgumentException(\"比較する値の型が異なる。\", nameof(obj));"
            );
            _source.AppendLine("    }");
        }
        AppendOperator("op_LessThan", "<");
        AppendOperator("op_LessThanOrEqual", "<=");
        AppendOperator("op_GreaterThan", ">");
        AppendOperator("op_GreaterThanOrEqual", ">=");
    }

    /// <summary>参照型の null 同士の等価と null のどの値よりも前の並び</summary>
    private void AppendOperator(string name, string token)
    {
        if (!HasOperator(name))
            Member(
                $"public static bool operator {token}({_operand} left, {_operand} right) => {Collections}.Comparer<{_self}>.Default.Compare(left, right) {token} 0;"
            );
    }

    /// <summary>宣言の順に調べた最初の異なる member の比較結果</summary>
    private void AppendComparisons(IEnumerable<IFieldSymbol> fields, string left, string right)
    {
        foreach (var field in fields)
        {
            var name = FieldName(field);
            _source.AppendLine("        {");
            _source.AppendLine(
                $"            int result = {Compare(field.Type, $"{left}.{name}", $"{right}.{name}")};"
            );
            _source.AppendLine("            if (result != 0) return result;");
            _source.AppendLine("        }");
        }
    }

    /// <summary>二つの値を比べる式
    /// string の値オブジェクトと同じ序数での比較
    /// 他の Comparer の既定の比較の使用</summary>
    private string Compare(ITypeSymbol valueType, string left, string right) =>
        valueType.SpecialType == SpecialType.System_String
            ? $"string.CompareOrdinal({left}, {right})"
            : $"{Collections}.Comparer<{Display(valueType)}>.Default.Compare({left}, {right})";
}
