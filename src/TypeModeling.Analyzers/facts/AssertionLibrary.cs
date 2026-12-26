using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace TypeModeling.Analyzers.Facts;

/// <summary>確かめた対象をそのまま返すアサーションの判定</summary>
/// <remarks>
/// 判定の根拠: 対象を返すアサーションを持つライブラリの名前空間
/// 型の形で判定しない理由: 対象を返す Assert.IsType&lt;T&gt;(object) と結果を作る Send&lt;T&gt;(object) の同じ形
/// 対象を返さない NUnit と FluentAssertions の不記載
/// </remarks>
internal static class AssertionLibrary
{
    /// <summary>対象を返すアサーションを宣言する名前空間</summary>
    private static readonly ImmutableArray<string> Namespaces =
    [
        "TUnit.Assertions",
        "Xunit",
        "Microsoft.VisualStudio.TestTools.UnitTesting",
        "Shouldly",
    ];

    /// <summary>アサーションの呼び出しかの判定</summary>
    /// <param name="invocation">method の呼び出し</param>
    /// <returns>ライブラリの method かライブラリの型かその派生を返す method の呼び出しなら true</returns>
    /// <remarks>返す型の判定の対象: await で対象を返す TUnit の Assertion とその派生の独自のアサーション</remarks>
    internal static bool IsAssertion(IInvocationOperation invocation)
    {
        if (Contains(invocation.TargetMethod.ContainingNamespace))
            return true;

        for (var type = invocation.Type; type is not null; type = type.BaseType)
        {
            if (Contains(type.ContainingNamespace))
                return true;
        }

        return false;
    }

    /// <summary>ライブラリの名前空間かその内側かの判定</summary>
    /// <param name="candidate">symbol を宣言する名前空間
    /// 名前空間に属さない型なら null</param>
    /// <returns>ライブラリの名前空間と同じかその内側なら true</returns>
    private static bool Contains(INamespaceSymbol? candidate)
    {
        for (
            var current = candidate;
            current is { IsGlobalNamespace: false };
            current = current.ContainingNamespace
        )
        {
            if (Namespaces.Contains(current.ToDisplayString()))
                return true;
        }

        return false;
    }
}
