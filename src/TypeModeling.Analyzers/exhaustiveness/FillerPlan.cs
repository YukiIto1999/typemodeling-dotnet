using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>switch に足す、存在しない値を覆う pattern</summary>
/// <param name="Leading">元の arm より前に置く pattern</param>
/// <param name="Trailing">元の arm より後に置く、値を持たない型の pattern</param>
/// <remarks>
/// 値を持たない型の arm は Rust と同じく書いてもよいので、元の arm を到達できないものにしないよう後に置く。
/// 後に置いた pattern が元の arm で既に扱われて到達できないことは、網羅の判定に影響しない
/// </remarks>
internal sealed record FillerPlan(ImmutableArray<string> Leading, ImmutableArray<string> Trailing)
{
    /// <summary>足す pattern の無い計画</summary>
    internal static FillerPlan None { get; } = new([], []);

    /// <summary>外の非網羅の型を開く試験で、null にだけ当たるものへ書き換える元の部分 pattern</summary>
    internal ImmutableArray<SyntaxNode> Opened { get; init; } = [];
}
