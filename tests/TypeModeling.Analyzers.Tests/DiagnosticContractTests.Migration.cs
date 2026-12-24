using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.Analyzers.Tests;

/// <summary>利用者へ公開する診断と抑止の ID・重大度・題・メッセージの契約</summary>
public sealed partial class DiagnosticContractTests
{
    /// <summary>UnionDeclarationMigratableAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionDeclarationMigratableAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionDeclarationMigratableAnalyzer(),
            [
                "TYPMOD301 | Info | C# 15 の union 宣言に書き換えられる [Union] の宣言 | [Union] と Case で宣言した '{0}' は、C# 15 の union 宣言 'union {0}({1})' に書き換えられる。",
                "TYPMOD308 | Info | 値型の case を box する C# 15 の union 宣言に書き換えられる [Union] の宣言 | [Union] と Case で宣言した '{0}' は、値型の case を object に box する C# 15 の union 宣言 'union {0}({1})' に書き換えられる。box しない生成の形を選ぶなら書き換えない。",
            ]
        );

    /// <summary>ClosedClassMigrationAnalyzer が公開する診断</summary>
    [Test]
    public Task ClosedClassMigrationAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ClosedClassMigrationAnalyzer(),
            [
                "TYPMOD303 | Info | C# 15 の closed に書き換えられる [Closed] abstract の宣言 | [Closed] abstract の '{0}' は C# 15 の closed で宣言できる。[Closed] と abstract を外し、closed を付ける。",
            ]
        );

    /// <summary>UnionInterfaceConversionAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionInterfaceConversionAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionInterfaceConversionAnalyzer(),
            [
                "TYPMOD307 | Info | C# 15 の union 変換に書き換えられる interface の case からの new による構築 | interface 型の case の値からの '{0}' の構築は C# 15 の union 変換で書ける。new を外し、値をそのまま '{0}' に変換する。",
            ]
        );

    /// <summary>UnionPartialConstructorFormAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionPartialConstructorFormAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionPartialConstructorFormAnalyzer(),
            [
                "TYPMOD304 | Error | 撤去した partial コンストラクタの union 宣言の形 | partial コンストラクタで case 型 '{0}' を宣言する形は 0.6.0 で撤去した。partial void Case の宣言に書き換える。",
            ]
        );

    /// <summary>ValueObjectRecordFormAnalyzer が公開する診断</summary>
    [Test]
    public Task ValueObjectRecordFormAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new ValueObjectRecordFormAnalyzer(),
            [
                "TYPMOD305 | Error | 撤去した [ValueObject<T>] の record の値オブジェクトの形 | [ValueObject<T>] の record で値オブジェクト '{0}' を宣言する形は 0.6.0 で撤去した。[ValueObject] の sealed partial class に書き換える。",
            ]
        );

    /// <summary>EquatableClassAnalyzer が公開する診断</summary>
    [Test]
    public Task EquatableClassAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new EquatableClassAnalyzer(),
            [
                "TYPMOD325 | Info | C# 9 の record に書き換えられる [Equatable] の class とそれを case に持つ閉じた class | {0} は、get だけの property を位置引数にした C# 9 の record に書き換えられる。生成した With の method の呼び出しは with 式になる。",
            ]
        );

    /// <summary>UnionMatchingMigrationAnalyzer が公開する診断</summary>
    [Test]
    public Task UnionMatchingMigrationAnalyzer_publishes_its_diagnostics() =>
        AssertDiagnostics(
            new UnionMatchingMigrationAnalyzer(),
            [
                "TYPMOD302 | Info | C# 15 の union の照合に書き換えられる Value への照合 | union '{0}' の Value への照合は、C# 15 の union への照合に書き換えられる。",
                "TYPMOD306 | Info | C# 15 の一つの pattern に書き換えられる入れ子の union への照合 | union '{0}' の case の中の union への照合は、C# 15 の一つの入れ子の pattern に書き換えられる。",
            ]
        );
}
