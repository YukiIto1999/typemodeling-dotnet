using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>C# 9 より前の [Equatable] の class</summary>
public sealed partial class AddSequenceEqualityFixTests
{
    /// <summary>列と数を持つ [Equatable] の class とその等価を確かめる利用側</summary>
    private const string LineBeforeCSharp9 = """
        using System.Collections.Generic;
        using TypeModeling.Domain;

        [Equatable]
        public partial class Line
        {
            public Line(List<string?> codes, int count)
            {
                Codes = codes;
                Count = count;
            }

            public List<string?> Codes { get; }

            public int Count { get; }
        }

        public static class Cases
        {
            public static (string, bool, bool)[] All()
            {
                var line = new Line(new List<string?> { "a", null }, 1);
                return new[]
                {
                    ("same elements", line == new Line(new List<string?> { "a", null }, 1), true),
                    ("same hash", line.GetHashCode() == new Line(new List<string?> { "a", null }, 1).GetHashCode(), true),
                    ("as object", line.Equals((object)new Line(new List<string?> { "a", null }, 1)), true),
                    ("other count", line == new Line(new List<string?> { "a", null }, 2), false),
                    ("null", line == null, false),
                };
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var failures = new List<string>();
                foreach (var (name, actual, expected) in Cases.All())
                {
                    if (actual != expected)
                        failures.Add(name);
                }

                return string.Join(",", failures);
            }
        }
        """;

    /// <summary>C# 8 の [Equatable] の class への not の pattern を使わない Equals と GetHashCode
    /// 生成が足す Equals(object) と演算子だけの形</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Equatable_class_before_CSharp9_uses_negated_null_pattern()
    {
        var environment = Environment(LanguageVersion.CSharp8);
        var fixedSource = await Fix(LineBeforeCSharp9, environment);

        await Assert
            .That(fixedSource)
            .Contains(
                """
                    public int Count { get; }

                    public bool Equals(Line? other) =>
                        !(other is null)
                        && (ReferenceEquals(Codes, other.Codes) || !(Codes is null) && !(other.Codes is null) && System.Linq.Enumerable.SequenceEqual(Codes, other.Codes))
                        && EqualityComparer<int>.Default.Equals(Count, other.Count);
                """
            );
        await Assert.That(Failures(fixedSource, environment)).IsEmpty();
    }
}
