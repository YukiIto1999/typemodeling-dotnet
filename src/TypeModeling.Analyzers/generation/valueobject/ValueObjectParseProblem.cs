using System.Linq;
using Microsoft.CodeAnalysis;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>基底値を定める Parse が一つに定まらない理由</summary>
internal static class ValueObjectParseProblem
{
    /// <summary>Parse の署名が定まらない理由の文</summary>
    /// <param name="type">値オブジェクトの型</param>
    /// <param name="result">Result の定義。compilation が解決できなければ null</param>
    /// <returns>候補が無い、署名に当たるものが複数ある、最初の候補が署名に当たらない、のいずれかの理由</returns>
    internal static string Reason(INamedTypeSymbol type, INamedTypeSymbol? result)
    {
        var candidates = type.GetMembers(ValueObjectContract.ParseName)
            .OfType<IMethodSymbol>()
            .Where(static method => method.MethodKind == MethodKind.Ordinary)
            .ToArray();
        if (candidates.Length == 0)
            return "Parse が見つからない。";

        var matches = candidates.Count(method => ValueObjectContract.IsParse(method, type, result));
        if (matches > 1)
            return $"Parse の署名に当たる method が {matches} 個あり、基底値の型が一つに定まらない。";

        return Mismatch(candidates[0], type);
    }

    /// <summary>候補の method が署名に当たらない理由</summary>
    /// <param name="method">Parse という名前の method</param>
    /// <param name="type">値オブジェクトの型</param>
    /// <returns>最初に当たらない条件の文</returns>
    private static string Mismatch(IMethodSymbol method, INamedTypeSymbol type)
    {
        if (!method.IsStatic)
            return "Parse は static ではない。";

        if (method.Arity != 0)
            return "Parse は型引数を持つ。";

        if (method.DeclaredAccessibility != Accessibility.Public)
            return "Parse は public ではない。";

        if (method.Parameters.IsEmpty)
            return "Parse は引数を取らない。";

        if (method.Parameters.Any(static parameter => parameter.RefKind != RefKind.None))
            return "Parse は値渡しでない引数を取る。";

        return "Parse の返却型 "
            + method.ReturnType.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat)
            + " は Result<"
            + type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            + ", TFailure> ではない。";
    }
}
