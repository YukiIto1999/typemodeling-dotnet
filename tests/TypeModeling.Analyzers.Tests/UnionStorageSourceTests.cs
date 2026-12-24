using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.UnionFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>値型の case を持つ union 宣言の形に generator が足す source: case 別の保持・HasValue・TryGetValue</summary>
public sealed partial class UnionStorageSourceTests
{
    /// <summary>値型・Nullable・参照型の case を持つ union の公開の member の構築・null・読み出し・代入での振る舞い</summary>
    [Test]
    public async Task Value_type_case_union_constructs_reads_and_assigns_each_case()
    {
        var failures = Execute(
            """
            using System.Runtime.CompilerServices;

            public sealed record Cat(string Name);

            [Union]
            public readonly partial struct Reading
            {
                partial void Case(int value);
                partial void Case(int? maybe);
                partial void Case(Cat cat);
            }

            public static class Check
            {
                public static string Run()
                {
                    var failures = new System.Collections.Generic.List<string>();
                    var tama = new Cat("Tama");
                    var number = new Reading(5);
                    if (!number.HasValue || !(number.Value is int boxed) || boxed != 5)
                        failures.Add("Value of int");
                    if (!number.TryGetValue(out int got) || got != 5 || number.TryGetValue(out Cat? notCat) || notCat is not null)
                        failures.Add("TryGetValue of int");
                    if (!new Reading((int?)7).TryGetValue(out int some) || some != 7)
                        failures.Add("TryGetValue of int? with a value");
                    foreach (var empty in new[] { new Reading((int?)null), new Reading((Cat)null!), default })
                    {
                        if (empty.HasValue || empty.Value is not null || empty.TryGetValue(out int _) || empty.TryGetValue(out Cat? _))
                            failures.Add("null or default");
                    }

                    var feline = new Reading(tama);
                    if (!feline.HasValue || !ReferenceEquals(feline.Value, tama) || !feline.TryGetValue(out Cat? cat) || !ReferenceEquals(cat, tama) || feline.TryGetValue(out int _))
                        failures.Add("Cat");
                    Reading assigned = 9;
                    if (!assigned.TryGetValue(out int nine) || nine != 9)
                        failures.Add("assignment of int");
                    assigned = tama;
                    if (!assigned.TryGetValue(out Cat? again) || !ReferenceEquals(again, tama) || assigned.TryGetValue(out int _))
                        failures.Add("reassignment of Cat");
                    return string.Join(", ", failures);
                }
            }
            """
        );

        await Assert.That(failures).IsEmpty();
    }

    /// <summary>値型の case を持つ union の生成 source が警告もエラーも出さずに compile できる言語版と case 型の組</summary>
    /// <param name="languageVersion">検査対象の言語版</param>
    /// <param name="declaration">union 宣言の型の名前と制約</param>
    /// <param name="cases">partial void Case の引数</param>
    [Test]
    [MethodDataSource(nameof(CompilingShapes))]
    public async Task Value_type_case_unions_compile_cleanly(
        LanguageVersion languageVersion,
        string declaration,
        string cases
    )
    {
        var constructors = cases
            .Split('|')
            .Aggregate("", (text, parameter) => text + $"partial void Case({parameter});\n");
        var compilation = Generate(
            $$"""
            using System.Runtime.CompilerServices;

            public sealed class Cat { }
            public enum Color { Red }

            [Union]
            public readonly partial struct {{declaration}}
            {
                {{constructors}}
            }
            """,
            languageVersion
        );

        var problems = compilation
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToArray();
        await Assert.That(problems).IsEmpty();
    }

    /// <summary>compile を確かめる言語版と case 型の組</summary>
    /// <returns>言語版・union 宣言の型の名前と制約・partial void Case の引数</returns>
    public static IEnumerable<Func<(LanguageVersion, string, string)>> CompilingShapes()
    {
        string[][] shapes =
        [
            ["Box", "int value|string text|long? number|System.IComparable comparable"],
            ["Box", "Color color|System.Enum any|in System.DateTime? when"],
            ["Box", "int number|dynamic any"],
            ["Box<T>", "T value|Cat cat"],
            ["Box<T> where T : struct", "T value|T? maybe|object any"],
            ["Box<T, U> where T : class", "T value|U other|int number"],
            [
                "Box<T> where T : notnull",
                "System.Collections.Generic.List<T> list|T value|System.ValueTuple<T, int> pair",
            ],
        ];
        foreach (
            var version in new[]
            {
                LanguageVersion.CSharp8,
                LanguageVersion.CSharp14,
                LanguageVersion.Preview,
            }
        )
        {
            foreach (var shape in shapes)
                yield return () => (version, shape[0], shape[1]);
        }
    }
}
