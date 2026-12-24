using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.ValueObject;
using TypeModeling.Analyzers.Suppression.Exhaustiveness;

namespace TypeModeling.Analyzers.Tests;

/// <summary>利用者へ公開する診断と抑止の ID・重大度・題・メッセージの契約</summary>
public sealed partial class DiagnosticContractTests
{
    /// <summary>QuantityAnalyzer が公開する診断</summary>
    [Test]
    public Task QuantityAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new QuantityAnalyzer(),
            [
                "TYPMOD056 | Error | 数でない基底値を持つ [Quantity] の値オブジェクト | '{0}' に [Quantity] を付けるには、数の型（整数、浮動小数点、decimal）の基底値一つを持つ [ValueObject] の sealed partial class か readonly partial struct にする。",
            ]
        );

    /// <summary>ValueObjectConstructionAnalyzer が公開する診断</summary>
    [Test]
    public Task ValueObjectConstructionAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ValueObjectConstructionAnalyzer(),
            [
                "TYPMOD024 | Error | 値オブジェクトの宣言の外での new による構築 | 値オブジェクト '{0}' を自身の宣言の外で new で構築すると Parse の検証を迂回する。Parse を呼び（旧形の record では Create を呼び、複製を with で作り）、失敗しない組み立ては値オブジェクト自身の member に置く。",
            ]
        );

    /// <summary>ValueObjectShapeAnalyzer が公開する診断</summary>
    [Test]
    public Task ValueObjectShapeAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ValueObjectShapeAnalyzer(),
            [
                "TYPMOD023 | Error | ValueObject の宣言の形が不適合 | 型 {0} は検証を経ずに構築も書込もできない宣言にする。基底型のない sealed partial class か readonly partial struct とし、外側の型も partial にし、コンストラクタ、生成する Value と field の property、書き込める field、property、indexer を宣言しない。{1}",
            ]
        );

    /// <summary>ValueObjectStructDefaultAnalyzer が公開する診断</summary>
    [Test]
    public Task ValueObjectStructDefaultAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ValueObjectStructDefaultAnalyzer(),
            [
                "TYPMOD032 | Error | struct の値オブジェクトの default と引数なしの構築 | struct の値オブジェクト '{0}' の default と引数なしの構築は Parse の検証を経ない値を作り、その Value と field の property は InvalidOperationException を投げる。Parse で作る。",
            ]
        );

    /// <summary>網羅の抑止が公開する抑止規則</summary>
    [Test]
    public async Task The_exhaustiveness_suppressor_publishes_its_suppressions()
    {
        var suppressions = new ExhaustivenessSuppressor().SupportedSuppressions.Select(rule =>
            $"{rule.Id} | {rule.SuppressedDiagnosticId} | {rule.Justification}"
        );

        await Assert
            .That(suppressions)
            .IsEquivalentTo([
                "TYPMOD101 | CS8509 | 閉じた型の全ての値を扱う switch 式は網羅である。",
                "TYPMOD102 | CS8524 | 閉じた enum は名前のない値を取らないので、全ての member を扱う switch 式は網羅である。",
                "TYPMOD103 | CS8846 | 閉じた型の全ての値を when のない arm が扱う switch 式は網羅である。",
            ]);
    }
}
