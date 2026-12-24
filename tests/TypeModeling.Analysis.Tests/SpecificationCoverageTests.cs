using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Analysis.Tests;

/// <summary>この project が受け持つ能力の検査と仕様の照合</summary>
public sealed class SpecificationCoverageTests
{
    /// <summary>build の取り込みの検査を持つ能力のこの project のテストによる名指しか台帳への記載</summary>
    /// <remarks>失敗の出力に食い違いを全て並べるための一つの文字列での比較</remarks>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Every_capability_this_project_verifies_is_named_by_a_test() =>
        await Assert
            .That(
                string.Join(
                    "\n",
                    VerificationCoverage.Reconcile(
                        typeof(SpecificationCoverageTests).Assembly,
                        Verification.BuildIntegration
                    )
                )
            )
            .IsEmpty();
}
