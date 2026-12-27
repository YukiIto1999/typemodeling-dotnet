using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD325 が報告する class と報告しない class の境界</summary>
public sealed partial class EquatableClassFixTests
{
    /// <summary>状態の property の Size と Name の間に member を置いた [Equatable] の class</summary>
    /// <param name="member">間に置く member</param>
    /// <returns>source</returns>
    private static string Box(string member) => $$"""
        using TypeModeling.Domain;

        namespace Probe
        {
            [Equatable]
            public sealed partial class Box
            {
                public int Size { get; }

                {{member}}

                public string Name { get; }

                public Box(int size, string name)
                {
                    Size = size;
                    Name = name;
                }
            }
        }
        """;

    private static Task<IReadOnlyList<string>> ReportedIn(string source) =>
        CodeFixApplication.Reported(
            new FixSources(source, null),
            SpecifiedFixes.MigrateEquatableClass,
            Probe
        );

    /// <summary>record にすると等価か表示か compile の結果が変わる member を持つ class への報告の無さ</summary>
    /// <param name="member">状態の property の間に置く member</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("private readonly int hidden = 1;")]
    [Arguments("public bool IsLarge => Size > 10;")]
    [Arguments("public event System.Action? Changed { add { } remove { } }")]
    [Arguments("private void EqualityContract() { }")]
    [Arguments("private void PrintMembers() { }")]
    [Arguments("public void Deconstruct(out int size) => size = Size;")]
    [Arguments("public Box Clone() => this;")]
    [Arguments("public bool Equals(Box? other) => other is not null;")]
    [Arguments("public override bool Equals(object? other) => other is Box;")]
    [Arguments("public static bool operator ==(Box box, int size) => box.Size == size;")]
    public async Task Member_that_a_record_would_change_blocks_the_report(string member)
    {
        await Assert.That(await ReportedIn(Box(member))).IsEmpty();
    }

    /// <summary>record にしても意味の変わらない member を持つ class の書き換えと compile</summary>
    /// <param name="member">状態の property の間に置く member</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("private bool IsLarge => Size > 10;")]
    [Arguments("public static int Largest => 10;")]
    [Arguments("public static event System.Action? Changed { add { } remove { } }")]
    [Arguments("public bool Equals(string other) => Name == other;")]
    [Arguments("public static bool operator !(Box box) => box.Size == 0;")]
    public async Task Member_with_the_same_meaning_in_a_record_is_kept(string member)
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(Box(member), null),
            SpecifiedFixes.MigrateEquatableClass,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).Contains("sealed record Box(int Size, string Name)");
        await Assert.That(migrated.Source).Contains(member);
        await Assert.That(FixCompilation.Errors(Probe, migrated)).IsEmpty();
    }

    /// <summary>位置引数から同じ property を合成できない状態を持つ class への報告の無さ</summary>
    /// <param name="property">状態の property の宣言</param>
    /// <param name="parameter">property に代入する引数</param>
    /// <returns>照合の完了</returns>
    /// <remarks>
    /// accessor の属性: 位置引数に書く場所の無い属性
    /// GetType: record が property を合成しない基底の member と同じ名前
    /// string? と string: 書き換えで片方に揃う型
    /// </remarks>
    [Test]
    [Arguments("public int Value { [System.Obsolete] get; }", "int value")]
    [Arguments("public new int GetType { get; }", "int value")]
    [Arguments("public string? Value { get; }", "string value")]
    public async Task State_without_an_equal_positional_parameter_blocks_the_report(
        string property,
        string parameter
    )
    {
        var name = property.Contains("GetType", StringComparison.Ordinal) ? "GetType" : "Value";
        var source = $$"""
            using TypeModeling.Domain;

            namespace Probe
            {
                [Equatable]
                public sealed partial class Holder
                {
                    {{property}}

                    public Holder({{parameter}}) => {{name}} = value;
                }
            }
            """;

        await Assert.That(await ReportedIn(source)).IsEmpty();
    }

    /// <summary>状態の無い class の引数の無いコンストラクタの保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Class_without_state_keeps_its_constructor()
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(
                """
                using TypeModeling.Domain;

                namespace Probe;

                [Equatable]
                public sealed partial class Unit
                {
                    /// <summary>構築</summary>
                    public Unit() { }
                }
                """,
                null
            ),
            SpecifiedFixes.MigrateEquatableClass,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert
            .That(migrated!.Source)
            .IsEqualTo(
                """
                using TypeModeling.Domain;

                namespace Probe;

                public sealed record Unit
                {
                    /// <summary>構築</summary>
                    public Unit() { }
                }
                """
            );
    }

    /// <summary>record を使える最初の版からの報告</summary>
    /// <param name="version">言語の版</param>
    /// <param name="count">報告の数</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(LanguageVersion.CSharp8, 0)]
    [Arguments(LanguageVersion.CSharp9, 1)]
    public async Task Report_starts_at_the_version_with_records(LanguageVersion version, int count)
    {
        var reported = await CodeFixApplication.Reported(
            new FixSources(Box("private bool IsLarge => Size > 10;"), null),
            SpecifiedFixes.MigrateEquatableClass,
            Probe with
            {
                ParseOptions = new CSharpParseOptions(version),
            }
        );

        await Assert.That(reported.Count).IsEqualTo(count);
    }

    /// <summary>書き換える宣言の数に合う診断の本文
    /// [Equatable] の case の無い閉じた class への報告の無さ</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Message_names_the_class_or_the_closed_class_with_its_cases()
    {
        const string source = """
            using TypeModeling.Domain;

            namespace Probe;

            [Equatable]
            public sealed partial class Alone { }

            [Closed]
            public abstract partial class Shape
            {
                [Equatable]
                public sealed partial class Circle : Shape { }
            }

            [Closed]
            public abstract partial class Nothing { }
            """;
        const string rewrite =
            " は、get だけの property を位置引数にした C# 9 の record に書き換えられる。生成した With の method の呼び出しは with 式になる。";

        await Assert
            .That(await ReportedIn(source))
            .IsEquivalentTo([
                "TYPMOD325: [Equatable] の class 'Alone'" + rewrite,
                "TYPMOD325: 閉じた class 'Shape' と [Equatable] の case" + rewrite,
            ]);
    }
}
