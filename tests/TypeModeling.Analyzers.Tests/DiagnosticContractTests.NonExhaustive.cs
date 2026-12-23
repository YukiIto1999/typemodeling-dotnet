using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.NonExhaustive;

namespace TypeModeling.Analyzers.Tests;

/// <summary>利用者へ公開する診断と抑止の ID・重大度・題・メッセージの契約</summary>
public sealed partial class DiagnosticContractTests
{
    /// <summary>NonExhaustiveMatchAnalyzer が公開する診断</summary>
    [Test]
    public Task NonExhaustiveMatchAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new NonExhaustiveMatchAnalyzer(),
            [
                "TYPMOD034 | Error | 外の assembly で NonExhaustive を付けた型の、残りの arm の無い照合 | {0} は定義した assembly の外では後から case を足せるので、知っている case を全て扱っても照合に残りの arm が要る。",
            ]
        );

    /// <summary>NonExhaustiveConstructionAnalyzer が公開する診断</summary>
    [Test]
    public Task NonExhaustiveConstructionAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new NonExhaustiveConstructionAnalyzer(),
            [
                "TYPMOD035 | Error | 外の assembly で NonExhaustive を付けた型の構築と分解 | {0} は定義した assembly の外では後から member を足せるので、{1}できない。定義した assembly が用意した生成の method と property を使う。",
            ]
        );
}
