using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ValueObjectConstructionFixture;
using static TypeModeling.Analyzers.Tests.ValueObjectSources;

namespace TypeModeling.Analyzers.Tests;

/// <summary>別の generator が通常の出力で足した member に対する診断</summary>
/// <remarks>最終の compilation を見る analyzer だけによる検出
/// 理由: 通常の出力が ValueObject の generator の入力にならないこと</remarks>
public sealed class Typmod023GeneratedMemberTests
{
    /// <summary>別の generator が足したコンストラクタと書き込める状態の診断</summary>
    /// <param name="members">別の generator が型の本体へ足す member</param>
    /// <param name="reasons">期待する不適合理由</param>
    /// <returns>非同期 assertion</returns>
    [Test]
    [Arguments("public Positive() { }", "コンストラクタ Positive() を宣言している。")]
    [Arguments(
        "public int Extra { get; set; }",
        "set か init を持つ property Extra を宣言している。"
    )]
    [Arguments("public int Extra;", "書き込める field Extra を宣言している。")]
    [Arguments(
        "public int this[int index] { get => 0; init { } }",
        "set か init を持つ indexer this[int] を宣言している。"
    )]
    public async Task Typmod023_reports_each_member_that_another_generator_adds(
        string members,
        string reasons
    )
    {
        var analysis = await Observe(
            Declare(SealedPositive),
            $$"""
            namespace Probe;

            public sealed partial class Positive
            {
                {{members}}
            }
            """
        );

        await AssertTypmod023(analysis, reasons);
    }

    /// <summary>別の generator が足した interface の明示実装の indexer の診断</summary>
    [Test]
    public async Task Typmod023_reports_an_explicit_interface_indexer_that_another_generator_adds()
    {
        var analysis = await Observe(
            Declare(SealedPositive),
            """
            namespace Probe;

            public interface ISlots
            {
                int this[int index] { get; set; }
            }

            public sealed partial class Positive : ISlots
            {
                int ISlots.this[int index] { get => 0; set { } }
            }
            """
        );

        await AssertCompiles(analysis);
        await AssertTypmod023(analysis, "set か init を持つ indexer this[int] を宣言している。");
    }
}
