using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using static TypeModeling.Analyzers.Tests.AddMissingCasesFixTests;
using static TypeModeling.Analyzers.Tests.ExhaustivenessAssertions;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>switch 全体の部分 pattern の数の予算を超える switch の未判定としての扱い</summary>
/// <remarks>未判定の switch の網羅とみなさない扱い
/// switch 式での網羅の警告の保持
/// switch 文での扱わない case を残す診断</remarks>
public sealed class ElementBudgetTests
{
    /// <summary>一つの arm が部分 pattern を二つ持つときに予算を十分に超える arm の数</summary>
    private const int Wide = 2500;

    /// <summary>手で書く switch の幅として予算に収まる arm の数</summary>
    private const int Moderate = 500;

    /// <summary>property を持つ閉じた型の宣言</summary>
    private const string Declarations = """
        using TypeModeling.Domain;

        namespace Probe;

        [Closed]
        public abstract record PaymentState
        {
            private PaymentState() { }
            public int Code => 0;
            public sealed record Pending : PaymentState;
            public sealed record Settled : PaymentState;
        }
        """;

    /// <summary>予算を超える arm を持つ switch 式の網羅の警告を抑止しない扱い</summary>
    /// <returns>検証の完了</returns>
    [Test]
    public Task A_switch_expression_over_the_budget_keeps_the_switch_not_exhaustive() =>
        AssertNotExhaustive(Expression(Wide));

    /// <summary>予算に収まる幅の switch 式の網羅の判定</summary>
    /// <returns>検証の完了</returns>
    [Test]
    public Task A_switch_expression_within_the_budget_stays_exhaustive() =>
        AssertExhaustive(Expression(Moderate));

    /// <summary>予算を超えるラベルを持つ default 節の無い switch 文の TYPMOD033 での報告</summary>
    /// <returns>照合の完了</returns>
    /// <remarks>全ての case を扱っても判定できない文の網羅とみなさない扱い</remarks>
    [Test]
    public async Task A_switch_statement_over_the_budget_is_reported_as_not_exhaustive()
    {
        var reported = await CodeFixApplication.Reported(
            new FixSources(Statement(Wide), null),
            SpecifiedFixes.AddMissingCases,
            Probe
        );

        await Assert
            .That(reported.Select(text => text[..text.IndexOf(':', StringComparison.Ordinal)]))
            .IsEquivalentTo(["TYPMOD033"]);
    }

    /// <summary>予算に収まる幅の全ての case を扱う switch 文の報告の対象外</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task A_switch_statement_within_the_budget_is_not_reported()
    {
        var reported = await CodeFixApplication.Reported(
            new FixSources(Statement(Moderate), null),
            SpecifiedFixes.AddMissingCases,
            Probe
        );

        await Assert.That(reported).IsEmpty();
    }

    /// <summary>Code の値ごとの arm の後に全ての case の arm を置く switch 式</summary>
    /// <param name="width">Code の値ごとの arm の数</param>
    /// <returns>網羅する switch 式を持つ source</returns>
    private static string Expression(int width) =>
        Declarations
        + $$"""

            internal static class Handler
            {
                internal static int Describe(PaymentState state) => state switch
                {
                    {{string.Concat(
                Enumerable.Range(0, width).Select(code =>
                    $"PaymentState.Pending {{ Code: {code} }} => 0,\n"
                )
            )}}
                    PaymentState.Pending => 1,
                    PaymentState.Settled => 2,
                };
            }
            """;

    /// <summary>Code の値ごとのラベルの後に全ての case のラベルを置く switch 文</summary>
    /// <param name="width">Code の値ごとのラベルの数</param>
    /// <returns>全ての case を扱う default 節の無い switch 文を持つ source</returns>
    private static string Statement(int width) =>
        Declarations
        + $$"""

            internal static class Handler
            {
                internal static int Describe(PaymentState state)
                {
                    switch (state)
                    {
                        {{string.Concat(
                Enumerable.Range(0, width).Select(code =>
                    $"case PaymentState.Pending {{ Code: {code} }}:\n"
                )
            )}}
                            return 0;
                        case PaymentState.Pending:
                            return 1;
                        case PaymentState.Settled:
                            return 2;
                    }

                    return 3;
                }
            }
            """;
}
