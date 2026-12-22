using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.CaseShape;
using TypeModeling.Analyzers.Diagnostics.ClosedEnum;
using TypeModeling.Analyzers.Diagnostics.ClosedType;
using TypeModeling.Analyzers.Diagnostics.ExplicitCase;
using TypeModeling.Analyzers.Diagnostics.MustUse;
using TypeModeling.Analyzers.Diagnostics.Ordering;
using TypeModeling.Analyzers.Diagnostics.ResultUsage;
using TypeModeling.Analyzers.Diagnostics.UninitializedUnion;
using TypeModeling.Analyzers.Diagnostics.UninhabitedValue;
using TypeModeling.Analyzers.Diagnostics.UnionNull;
using TypeModeling.Analyzers.Diagnostics.UnionPattern;
using TypeModeling.Analyzers.Diagnostics.UnionType;
using TypeModeling.Analyzers.Diagnostics.UnreachableArm;
using TypeModeling.Analyzers.Diagnostics.ValueObject;
using TypeModeling.Analyzers.Suppression.Exhaustiveness;

namespace TypeModeling.Analyzers.Tests;

/// <summary>利用者へ公開する診断と抑止の ID、重大度、題、メッセージの契約</summary>
public sealed class DiagnosticContractTests
{
    /// <summary>CaseShapeAnalyzer が公開する診断</summary>
    [Test]
    public Task CaseShapeAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new CaseShapeAnalyzer(),
            [
                "TYPMOD030 | Warning | 閉じた型と union の case 型の書き込める field、property、indexer | case 型 '{0}' の '{1}' は書き込めるので、作った後に値が変わる。get か init だけの property か、readonly の field にする。",
                "TYPMOD031 | Warning | 閉じた型と union の case の record が参照で比べる member を持つこと | record '{0}' の '{1}' は参照で比べる型 '{2}' なので、同じ内容の値が等しくならない。値で比べる型にするか、Equals を書く。",
            ]
        );

    /// <summary>ClosedEnumAnalyzer が公開する診断</summary>
    [Test]
    public Task ClosedEnumAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ClosedEnumAnalyzer(),
            [
                "TYPMOD018 | Error | 0 に当たる member のない閉じた enum | 閉じた enum '{0}' には、既定値 0 に当たる member が要る。",
                "TYPMOD019 | Error | 閉じた enum への member に当たらない変換 | 閉じた enum '{0}' へは、名前付きの member に当たる定数だけを変換できる。",
                "TYPMOD020 | Error | 閉じた enum の member に当たらない演算 | 閉じた enum '{0}' を返す演算は、定数どうしで名前付きの member に当たる結果だけを許す。",
            ]
        );

    /// <summary>ClosedClassInterfaceConversionAnalyzer が公開する診断</summary>
    [Test]
    public Task ClosedClassInterfaceConversionAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ClosedClassInterfaceConversionAnalyzer(),
            [
                "TYPMOD040 | Error | 閉じた階層のどの型も実装しない interface への変換 | 閉じた class '{0}' の階層のどの型も interface '{1}' を実装しないので、変換は必ず失敗する。",
            ]
        );

    /// <summary>ClosedTypeDeclarationAnalyzer が公開する診断</summary>
    [Test]
    public Task ClosedTypeDeclarationAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ClosedTypeDeclarationAnalyzer(),
            [
                "TYPMOD003 | Error | abstract でない閉じた class | 閉じた class '{0}' は abstract で宣言する。",
                "TYPMOD004 | Error | 別の assembly の閉じた class からの派生 | '{0}' は、別の assembly の閉じた class '{1}' を基底型にできない。",
                "TYPMOD005 | Error | 閉じた基底型で参照しない型引数 | '{0}' の型引数 '{1}' は、閉じた基底型 '{2}' で参照する。",
            ]
        );

    /// <summary>ExplicitCaseAnalyzer が公開する、診断の設定で有効にする診断</summary>
    [Test]
    public async Task ExplicitCaseAnalyzer_publishes_its_diagnostic_disabled_by_default()
    {
        var rule = new ExplicitCaseAnalyzer().SupportedDiagnostics.Single();

        await Assert
            .That($"{rule.Id} | {rule.DefaultSeverity} | {rule.Title} | {rule.MessageFormat}")
            .IsEqualTo(
                "TYPMOD021 | Error | 閉じた型の case を挙げない arm | "
                    + "この pattern は、'{0}' に後から足す case を受け取るか、受け取らないと確かめられない。case を一つずつ挙げ、not や list pattern の内側に置かない。"
            );
        await Assert.That(rule.Category).IsEqualTo("TypeModeling");
        await Assert.That(rule.IsEnabledByDefault).IsFalse();
    }

    /// <summary>IncomparableOrderingAnalyzer が公開する診断</summary>
    [Test]
    public Task IncomparableOrderingAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new IncomparableOrderingAnalyzer(),
            [
                "TYPMOD050 | Error | 比較できない型引数を持つ Result と Option の順序の比較 | '{0}' は比較できない型引数を持ち、順序を比べると実行時に ArgumentException を投げる。型引数に比較できる型を使うか、比べ方を IComparer で渡す。",
            ]
        );

    /// <summary>MustUseAnalyzer が公開する診断</summary>
    [Test]
    public Task MustUseAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new MustUseAnalyzer(),
            [
                "TYPMOD017 | Warning | 使わずに捨てた値 | '{0}' の値は使う必要がある。{1}捨てる場合は discard に代入して明示する。",
            ]
        );

    /// <summary>ResultUsageAnalyzer が公開する診断</summary>
    [Test]
    public Task ResultUsageAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ResultUsageAnalyzer(),
            [
                "TYPMOD016 | Error | case 型への cast による Result と Option の取り出し | {0} の Value を case 型へ cast すると、他の case で例外になる。網羅した switch 式、TryGetValue、Match で取り出す。",
            ]
        );

    /// <summary>UninitializedUnionAnalyzer が公開する診断</summary>
    [Test]
    public Task UninitializedUnionAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UninitializedUnionAnalyzer(),
            [
                "TYPMOD015 | Error | case を持たない union の値の構築 | default の '{0}' はどの case も持たない値になる。case の値から構築する。",
            ]
        );

    /// <summary>UninhabitedValueAnalyzer が公開する診断</summary>
    [Test]
    public Task UninhabitedValueAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UninhabitedValueAnalyzer(),
            [
                "TYPMOD029 | Error | 値を持たない型の値の構築 | '{0}' は値を持たない型で、null、default、cast、引数なしの構築で値を作れない。完了しない式は throw 式で書く。",
            ]
        );

    /// <summary>UnionNullAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionNullAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionNullAnalyzer(),
            [
                "TYPMOD028 | Warning | null を取りうる case 型を持つ union の照合で null を扱わないこと | union '{0}' は null を取りうる case 型を持つので、Value の照合は null を扱う。",
            ]
        );

    /// <summary>UnionPatternAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionPatternAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionPatternAnalyzer(),
            [
                "TYPMOD026 | Error | C# 15 より前の版での union の値への型の pattern の禁止 | union '{0}' の値への型の pattern は、C# 15 で Value に当たる意味に変わる。Value に当てる。",
                "TYPMOD027 | Warning | C# 15 より前の版での union への Value の property pattern | union '{0}' への Value の property pattern は、Roslyn 5.12 が C# 15 より前の版で error にする。Value の式に pattern を当てる。",
            ]
        );

    /// <summary>UnionTypeAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionTypeAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionTypeAnalyzer(),
            [
                "TYPMOD007 | Error | struct でない union 宣言 | union 宣言の形の '{0}' は partial struct で宣言する。",
                "TYPMOD008 | Error | union 宣言の instance field | union 宣言の形の '{0}' には、instance field、自動実装 property、field 形式の event を置けない。",
                "TYPMOD009 | Error | union 宣言の引数一つの公開コンストラクタ | union 宣言の形の '{0}' には、partial でない引数一つの公開コンストラクタを置けない。",
                "TYPMOD010 | Error | this 初期化子のない union 宣言のコンストラクタ | union 宣言の形の '{0}' のコンストラクタは、this 初期化子で他のコンストラクタを呼ぶ。",
                "TYPMOD011 | Error | union 宣言の union member provider | union 宣言の形の '{0}' は、union member provider の interface を使えない。",
                "TYPMOD012 | Error | union 構築子のない union 型 | union 型 '{0}' には、少なくとも一つの union 構築子が要る。",
                "TYPMOD013 | Error | Value のない union 型 | union 型 '{0}' には、公開の get を持つ object 型の instance property 'Value' が要る。",
                "TYPMOD014 | Error | partial でない型に入れ子の union 宣言 | union 宣言の形の '{0}' を入れ子にする型は、全て partial で宣言する。",
            ]
        );

    /// <summary>UnreachableArmAnalyzer が公開する診断</summary>
    [Test]
    public Task UnreachableArmAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnreachableArmAnalyzer(),
            [
                "TYPMOD006 | Error | 閉じた型の網羅で到達できない arm | 前の arm が閉じた型の全ての値を扱うので、この arm には到達できない。",
            ]
        );

    /// <summary>ValueObjectConstructionAnalyzer が公開する診断</summary>
    [Test]
    public Task ValueObjectConstructionAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ValueObjectConstructionAnalyzer(),
            [
                "TYPMOD024 | Error | 値オブジェクトの宣言の外での new による構築 | 値オブジェクト '{0}' を自身の宣言の外で new で構築すると Parse の検証を迂回する。Create を呼び、複製は with で作り、失敗しない組み立ては値オブジェクト自身の member に置く。",
            ]
        );

    /// <summary>ValueObjectShapeAnalyzer が公開する診断</summary>
    [Test]
    public Task ValueObjectShapeAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ValueObjectShapeAnalyzer(),
            [
                "TYPMOD023 | Error | ValueObject の宣言の形が不適合 | 型 {0} は検証を経ずに構築も書込もできない宣言にする。基底型のない sealed partial record とし、コンストラクタ、Value、書き込める field、property、indexer を宣言しない。{1}",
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

    /// <summary>診断の ID、重大度、題、メッセージ、分類、既定の有効の照合</summary>
    /// <param name="analyzer">照合する analyzer</param>
    /// <param name="expected">ID、重大度、題、メッセージの期待</param>
    /// <returns>照合の完了</returns>
    private static async Task AssertDiagnostics(DiagnosticAnalyzer analyzer, string[] expected)
    {
        var rules = analyzer.SupportedDiagnostics;
        var actual = rules.Select(rule =>
            $"{rule.Id} | {rule.DefaultSeverity} | {rule.Title} | {rule.MessageFormat}"
        );

        await Assert.That(actual).IsEquivalentTo(expected);
        await Assert
            .That(rules.All(rule => rule.Category == "TypeModeling" && rule.IsEnabledByDefault))
            .IsTrue();
    }
}
