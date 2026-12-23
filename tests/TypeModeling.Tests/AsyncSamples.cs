using TUnit.Assertions;
using TUnit.Assertions.Extensions;

namespace TypeModeling.Tests;

/// <summary>非同期の組み合わせ子の検証で、値を Task と ValueTask に包み、全ての版の結果を照らす補助</summary>
internal static class AsyncSamples
{
    /// <summary>完了済みの Task に包む</summary>
    internal static Task<T> Task<T>(T value) => System.Threading.Tasks.Task.FromResult(value);

    /// <summary>完了済みの ValueTask に包む</summary>
    internal static ValueTask<T> Value<T>(T value) => new(value);

    /// <summary>全ての版の結果が同期の版の結果と等しいことを確かめる</summary>
    internal static async Task AllEqual<T>(IEnumerable<T> variants, T expected)
    {
        foreach (var variant in variants)
            await Assert.That(variant).IsEqualTo(expected);
    }
}
