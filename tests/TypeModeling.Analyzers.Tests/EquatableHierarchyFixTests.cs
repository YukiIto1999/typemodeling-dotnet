using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Generation.Derivation;
using TypeModeling.Analyzers.Generation.NestedCase;
using TypeModeling.CodeFixes.Derivation;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD325 の code fix による閉じた class とその全ての [Equatable] の case の一度の record への書き換え</summary>
public sealed partial class EquatableHierarchyFixTests
{
    private static readonly FixEnvironment Probe = new(
        new CSharpParseOptions(LanguageVersion.CSharp14),
        new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable
        ),
        [
            .. CompilationReferences.Platform,
            MetadataReference.CreateFromFile(
                typeof(TypeModeling.Domain.EquatableAttribute).Assembly.Location
            ),
        ],
        [
            new DerivationGenerator().AsSourceGenerator(),
            new NestedCaseGenerator().AsSourceGenerator(),
        ],
        [new EquatableClassAnalyzer()],
        [new MigrateEquatableClassFix()]
    );

    /// <summary>generator が補っていた sealed と基底型の明示
    /// 閉じた class の値どうしの参照の比較の保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Closed_class_and_its_cases_become_records_at_once()
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(ClassUse, ClassLibrary),
            SpecifiedFixes.MigrateEquatableClass,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Library).IsEqualTo(RecordLibrary);
        await Assert.That(migrated.Source).IsEqualTo(RecordUse);
        await Assert.That(FixCompilation.Errors(Probe, migrated)).IsEmpty();
    }

    /// <summary>中間の閉じた class と型引数を持つ階層の書き換え
    /// 順序を生成する閉じた class だけの partial の保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Ordered_generic_hierarchy_keeps_partial_only_where_generated()
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(OrderedClass, null),
            SpecifiedFixes.MigrateEquatableClass,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(OrderedRecord);
        await Assert.That(FixCompilation.Errors(Probe, migrated)).IsEmpty();
    }

    /// <summary>record にできない case か状態か表示に出る property を持つ閉じた class への報告の無さ</summary>
    /// <param name="root">閉じた class の member</param>
    /// <param name="sibling">他の case の宣言</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("", "public sealed class Other : Shape { }")]
    [Arguments("", "[Equatable] public partial class Other { public int[] Items { get; } = []; }")]
    [Arguments("public string Label { get; } = string.Empty;", "")]
    [Arguments("public string Label => string.Empty;", "")]
    [Arguments("public virtual bool Equals(Shape other) => ReferenceEquals(this, other);", "")]
    [Arguments(
        "",
        "[Equatable] public partial class Other { public bool Equals(Shape? other) => other is Other; }"
    )]
    public async Task Hierarchy_that_a_record_would_change_is_left_alone(
        string root,
        string sibling
    )
    {
        var source = $$"""
            using TypeModeling.Domain;

            namespace Probe;

            [Closed]
            public abstract partial class Shape
            {
                {{root}}

                [Equatable]
                public partial class Circle
                {
                    public double Radius { get; }

                    public Circle(double radius) => Radius = radius;
                }

                {{sibling}}
            }
            """;

        var (_, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            SpecifiedFixes.MigrateEquatableClass,
            Probe
        );

        await Assert.That(failure).IsNotNull();
    }
}
