using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>複数 field の値オブジェクトの Parse の引数から作る property の名前の検査</summary>
internal static class ValueObjectFieldNames
{
    /// <summary>property の名前にならない Parse の引数の診断</summary>
    /// <remarks>診断の照合が読める public の field への配置
    /// 理由: SupportedDiagnostics に現れない generator の診断</remarks>
    public static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD051",
        title: "複数 field の値オブジェクトの、property の名前にならない Parse の引数",
        messageFormat: "値オブジェクト '{0}' の Parse の引数 '{1}' から作る property '{2}' は{3}。引数の名前を変える。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>generator が値オブジェクトに作る member と object から継ぐ member の名前</summary>
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    {
        "Equals",
        "GetHashCode",
        "ToString",
        "GetType",
        "MemberwiseClone",
        "ReferenceEquals",
        "Finalize",
        "Deconstruct",
        "CompareTo",
        ValueObjectContract.ParseName,
        "ValueObjectJsonConverter",
    };

    /// <summary>property の名前にならない最初の引数</summary>
    /// <param name="type">値オブジェクトの型</param>
    /// <param name="parse">検証の入口</param>
    /// <returns>診断の位置と文の引数
    /// 基底値一つの形か全ての引数が property の名前になるときの null</returns>
    internal static (Location Location, object[] MessageArguments)? Problem(
        INamedTypeSymbol type,
        IMethodSymbol parse
    )
    {
        if (parse.Parameters.Length == 1)
            return null;

        var seen = new Dictionary<string, IParameterSymbol>(StringComparer.Ordinal);
        foreach (var parameter in parse.Parameters)
        {
            var name = ValueObjectContract.FieldName(parameter);
            if (Reason(type, name, seen) is { } reason)
                return (
                    parameter.Locations.Length == 0 ? Location.None : parameter.Locations[0],
                    [type.Name, parameter.Name, name, reason]
                );

            seen.Add(name, parameter);
        }

        return null;
    }

    /// <summary>property の名前にならない理由</summary>
    /// <param name="type">値オブジェクトの型</param>
    /// <param name="name">引数から作る property の名前</param>
    /// <param name="seen">前の引数から作った property の名前と引数</param>
    /// <returns>型の名前・生成するか継ぐ member・前の引数と衝突する理由
    /// 衝突しなければ null</returns>
    private static string? Reason(
        INamedTypeSymbol type,
        string name,
        Dictionary<string, IParameterSymbol> seen
    )
    {
        if (name == type.Name)
            return "型の名前と同じ";

        if (Reserved.Contains(name))
            return "生成するか object から継ぐ member と同じ名前";

        return seen.TryGetValue(name, out var earlier)
            ? $"引数 '{earlier.Name}' の property と同じ名前"
            : null;
    }
}
