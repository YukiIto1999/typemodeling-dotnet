using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>union の class の member の中の this と base の Value への照合</summary>
public sealed partial class UnionMatchingMigrationFixTests
{
    /// <summary>自身と基底の Value を照合する member を持つ union の class</summary>
    private const string Outcome = """
        using System;
        using System.Runtime.CompilerServices;

        [Union]
        public class Outcome
        {
            private readonly object? held;
            public Outcome(int value) => held = value;
            public Outcome(string value) => held = value;
            public object? Value
            {
                get
                {
                    Func<Outcome, bool> number = other => Value is int;
                    return number(this) ? held : held;
                }
            }
            public bool HasValue => Value is int or string;
            public bool TryGetValue(out int number)
            {
                number = 0;
                return IsNumber();
                bool IsNumber() => this.Value is int;
            }
            public bool IsNumber() => Value is int;
            public bool IsText() => this.Value is string;
        }

        public sealed class Derived : Outcome
        {
            public Derived()
                : base(1) { }

            public bool IsBaseNumber() => base.Value is int;
        }
        """;

    /// <summary>union への照合が読む Value と HasValue と TryGetValue の中の this の照合への報告の無さ
    /// base の Value への照合への報告の無さ
    /// 他の member の中の this の照合の書き換え</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Only_members_that_matching_does_not_read_migrate_the_matching_of_this()
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(Outcome, null),
            SpecifiedFixes.MigrateUnionMatching,
            UnionMatchingSource.Preview
        );

        await Assert.That(failure).IsNull();
        await Assert
            .That(migrated!.Source)
            .IsEqualTo(
                Outcome
                    .Replace(
                        "bool IsNumber() => Value is int",
                        "bool IsNumber() => this is int",
                        StringComparison.Ordinal
                    )
                    .Replace(
                        "bool IsText() => this.Value is string",
                        "bool IsText() => this is string",
                        StringComparison.Ordinal
                    )
            );
        await Assert.That(FixCompilation.Errors(UnionMatchingSource.Preview, migrated)).IsEmpty();
    }
}
