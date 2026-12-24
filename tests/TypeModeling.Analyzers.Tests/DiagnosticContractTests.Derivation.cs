using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Derivation;

namespace TypeModeling.Analyzers.Tests;

/// <summary>利用者へ公開する診断と抑止の ID・重大度・題・メッセージの契約</summary>
public sealed partial class DiagnosticContractTests
{
    /// <summary>DerivationAnalyzer が公開する診断</summary>
    [Test]
    public Task DerivationAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new DerivationAnalyzer(),
            [
                "TYPMOD055 | Error | [Comparable] の型の、順序を持たない member と宣言の順を持たない case | '{0}' の順序を導けない。{1}",
                "TYPMOD057 | Warning | [Equatable] の型が参照で比べる member を持つこと | '{0}' の '{1}' は参照で比べる型 '{2}' なので、同じ内容の値が等しくならない。値で比べる型にするか、Equals を書く。",
            ]
        );
}
