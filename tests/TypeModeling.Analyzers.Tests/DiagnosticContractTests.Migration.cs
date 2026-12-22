using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.Analyzers.Tests;

/// <summary>利用者へ公開する診断と抑止の ID、重大度、題、メッセージの契約</summary>
public sealed partial class DiagnosticContractTests
{
    /// <summary>UnionDeclarationMigratableAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionDeclarationMigratableAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionDeclarationMigratableAnalyzer(),
            [
                "TYPMOD301 | Info | C# 15 の union 宣言に書き換えられる [Union] の宣言 | [Union] と Case で宣言した '{0}' は、C# 15 の union 宣言 'union {0}({1})' に書き換えられる。",
            ]
        );

    /// <summary>UnionPartialConstructorFormAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionPartialConstructorFormAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionPartialConstructorFormAnalyzer(),
            [
                "TYPMOD304 | Warning | 廃止を予告中の partial コンストラクタの union 宣言の形 | partial コンストラクタで case 型 '{0}' を宣言する形は 0.6.0 から廃止を予告中で、次の minor の版で消える。partial void Case の宣言に書き換える。",
            ]
        );
}
