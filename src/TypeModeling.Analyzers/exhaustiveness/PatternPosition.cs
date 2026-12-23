using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>switch の pattern が型を調べる部分値の位置</summary>
/// <param name="Path">入力から部分値への経路</param>
/// <param name="Type">その位置で pattern が受け取る型
/// 型のない式なら null</param>
/// <param name="Union">union 型の Value の位置か言語が Value に pattern を当てる union 型の位置のときのその union 型</param>
/// <param name="MatchesUnion">言語が union 型の値への pattern を Value に当てる位置なら true</param>
internal sealed record PatternPosition(
    PatternPath Path,
    ITypeSymbol? Type,
    INamedTypeSymbol? Union = null,
    bool MatchesUnion = false
);
