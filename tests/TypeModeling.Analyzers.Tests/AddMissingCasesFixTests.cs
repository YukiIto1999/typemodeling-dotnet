using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.ExhaustiveStatement;
using TypeModeling.CodeFixes.Exhaustiveness;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD025 の code fix が、扱わない case の節を throw の default 節の前に足すこと</summary>
public sealed class AddMissingCasesFixTests
{
    internal static readonly FixEnvironment Probe = new(
        new CSharpParseOptions(LanguageVersion.CSharp14),
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
        CompilationReferences.Platform,
        [],
        [new ExhaustiveStatementAnalyzer()],
        [new AddMissingCasesFix()]
    );

    /// <summary>閉じた class の階層の宣言。switch 文の前に置く</summary>
    internal const string Shapes = """
        using System;
        using TypeModeling.Domain;

        namespace Probe;

        [Closed]
        public abstract class Shape { }

        public sealed class Circle(int radius) : Shape
        {
            public int Radius { get; } = radius;
        }

        public sealed class Square : Shape { }

        public sealed class Triangle : Shape { }


        """;

    /// <summary>when の節を持つラベルは型を扱いきらないので型の節を足し、既に扱う型の節は足さない</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Adds_a_section_for_each_unhandled_subtype_including_one_guarded_by_when()
    {
        const string source = Shapes + """
            public static class Describer
            {
                public static string Describe(Shape shape)
                {
                    switch (shape)
                    {
                        case Circle c when c.Radius > 1:
                            return "big";
                        case Square:
                            return "square";
                        default:
                            throw new InvalidOperationException();
                    }
                }
            }
            """;
        const string expected = Shapes + """
            public static class Describer
            {
                public static string Describe(Shape shape)
                {
                    switch (shape)
                    {
                        case Circle c when c.Radius > 1:
                            return "big";
                        case Square:
                            return "square";
                        case Circle _:
                            throw new global::System.NotImplementedException();
                        case Triangle _:
                            throw new global::System.NotImplementedException();
                        default:
                            throw new InvalidOperationException();
                    }
                }
            }
            """;

        var (migrated, failure) = await CodeFixApplication.Apply(new FixSources(source, null), SpecifiedFixes.AddMissingCases, Probe);

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(expected);
    }

    /// <summary>閉じた enum は扱わない名前付きの member の定数のラベルを足す</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Adds_a_constant_section_for_each_unhandled_enum_member()
    {
        const string source = """
            using TypeModeling.Domain;

            namespace Probe;

            [Closed]
            public enum Status
            {
                Open,
                Closed,
                Pending,
            }

            public static class Describer
            {
                public static string Describe(Status status)
                {
                    switch (status)
                    {
                        case Status.Closed: return "closed";
                        default: throw new System.InvalidOperationException();
                    }
                }
            }
            """;
        const string expected = """
            using TypeModeling.Domain;

            namespace Probe;

            [Closed]
            public enum Status
            {
                Open,
                Closed,
                Pending,
            }

            public static class Describer
            {
                public static string Describe(Status status)
                {
                    switch (status)
                    {
                        case Status.Closed: return "closed";
                        case Status.Open: throw new global::System.NotImplementedException();
                        case Status.Pending: throw new global::System.NotImplementedException();
                        default: throw new System.InvalidOperationException();
                    }
                }
            }
            """;

        var (migrated, failure) = await CodeFixApplication.Apply(new FixSources(source, null), SpecifiedFixes.AddMissingCases, Probe);

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(expected);
    }

    /// <summary>扱わない値が入れ子の位置にだけ残るなら、入力の位置に足す節が無いので書き換えを提示しない</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Offers_no_fix_when_only_nested_values_are_unhandled()
    {
        const string source = """
            using TypeModeling.Domain;

            namespace Probe;

            [Closed]
            public enum Status
            {
                Open,
                Closed,
            }

            public static class Describer
            {
                public static string Describe((Status, Status) pair)
                {
                    switch (pair)
                    {
                        case (Status.Open, _):
                            return "open";
                        case (Status.Closed, Status.Open):
                            return "reopened";
                        default:
                            throw new System.InvalidOperationException();
                    }
                }
            }
            """;

        var (migrated, failure) = await CodeFixApplication.Apply(new FixSources(source, null), SpecifiedFixes.AddMissingCases, Probe);

        await Assert.That(migrated).IsNull();
        await Assert.That(failure).Contains("TypeModeling.AddMissingCases を提示しない");
    }
}
