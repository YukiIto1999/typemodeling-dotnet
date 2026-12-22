using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.Analyzers.Tests;

/// <summary>利用者へ公開する診断と抑止の ID、重大度、題、メッセージの契約</summary>
public sealed partial class DiagnosticContractTests
{
    /// <summary>UnionPartialConstructorFormAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionPartialConstructorFormAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionPartialConstructorFormAnalyzer(),
            [
                "TYPMOD304 | Warning | 廃止を予告中の partial コンストラクタの union 宣言の形 | partial コンストラクタで case 型 '{0}' を宣言する形は 0.6.0 から廃止を予告中で、次の minor の版で消える。partial void Case の宣言に書き換える。",
            ]
        );

    /// <summary>UnionMatchingMigrationAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionMatchingMigrationAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionMatchingMigrationAnalyzer(),
            [
                "TYPMOD302 | Info | C# 15 の union の照合に書き換えられる Value への照合 | union '{0}' の Value への照合は、C# 15 の union への照合に書き換えられる。",
                "TYPMOD306 | Info | C# 15 の一つの pattern に書き換えられる入れ子の Value への照合 | union '{0}' の case の中の union の Value への照合は、C# 15 の一つの入れ子の pattern に書き換えられる。",
            ]
        );
}
