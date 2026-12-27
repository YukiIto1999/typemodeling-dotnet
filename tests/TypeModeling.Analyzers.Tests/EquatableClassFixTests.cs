using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Generation.Derivation;
using TypeModeling.CodeFixes.Derivation;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD325 の code fix による [Equatable] の class の位置引数の sealed record への書き換え
/// 生成した With の呼び出しの with 式への書き換え</summary>
public sealed partial class EquatableClassFixTests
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
        [new DerivationGenerator().AsSourceGenerator()],
        [new EquatableClassAnalyzer()],
        [new MigrateEquatableClassFix()]
    );

    private const string ClassLibrary = """
        using TypeModeling.Domain;

        namespace Library;

        /// <summary>注文の行</summary>
        [Equatable]
        [System.Serializable]
        public sealed partial class Line
        {
            /// <summary>商品の符号</summary>
            [System.ComponentModel.Description("符号")]
            public string Code { get; }

            /// <summary>
            /// 数量
            /// </summary>
            public int Count { get; }

            /// <summary>行の構築</summary>
            /// <param name="code">商品の符号</param>
            /// <param name="count">数量</param>
            public Line(string code, int count = 1)
            {
                Code = code;
                this.Count = count;
            }

            /// <summary>数量を一つ増やした行。<see cref="WithCount(int)"/> で作る</summary>
            /// <returns>数量を一つ増やした行</returns>
            public Line Increment() => WithCount(Count + 1);

            /// <summary>数量が多いかの判定</summary>
            public bool IsLarge => Count > 10;
        }
        """;

    private const string RecordLibrary = """
        using TypeModeling.Domain;

        namespace Library;

        /// <summary>注文の行</summary>
        /// <param name="Code">商品の符号</param>
        /// <param name="Count">数量</param>
        [System.Serializable]
        public sealed record Line([property: System.ComponentModel.Description("符号")] string Code, int Count = 1)
        {
            /// <summary>数量を一つ増やした行。<see cref="Count"/> で作る</summary>
            /// <returns>数量を一つ増やした行</returns>
            public Line Increment() => this with { Count = Count + 1 };

            /// <summary>数量が多いかの判定</summary>
            public bool IsLarge => Count > 10;
        }
        """;

    private const string ClassUse = """
        using Library;

        namespace Probe;

        internal static class Use
        {
            internal static Line Create() => new Line(code: "a", count: 2);

            internal static Line Rename(Line line) => line.WithCode("b").WithCount(3);

            internal static bool Same(Line line, Line other) => line.WithCount(1) == other;

            internal static void Discard(Line line)
            {
                line.WithCount(4);
            }
        }
        """;

    private const string RecordUse = """
        using Library;

        namespace Probe;

        internal static class Use
        {
            internal static Line Create() => new Line(Code: "a", Count: 2);

            internal static Line Rename(Line line) => (line with { Code = "b" }) with { Count = 3 };

            internal static bool Same(Line line, Line other) => (line with { Count = 1 }) == other;

            internal static void Discard(Line line)
            {
                _ = line with { Count = 4 };
            }
        }
        """;

    private const string ComparableClass = """
        using TypeModeling.Domain;

        namespace Probe;

        [Equatable, Comparable]
        public sealed partial class Point
        {
            public int X { get; }

            public Point(int x) => X = x;
        }
        """;

    private const string ComparableRecord = """
        using TypeModeling.Domain;

        namespace Probe;

        [Comparable]
        public sealed partial record Point(int X);
        """;

    /// <summary>属性・文書化の comment・他の member を保つ record への書き換え
    /// 別の project の With の呼び出しと名前付きの引数の書き換え</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Class_becomes_positional_record_and_with_calls_become_with_expressions()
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

    /// <summary>[Comparable] の生成のための partial の保持
    /// 他の member が無いときの本体の無い record</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Comparable_class_keeps_partial_and_loses_empty_body()
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(ComparableClass, null),
            SpecifiedFixes.MigrateEquatableClass,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(ComparableRecord);
        await Assert.That(FixCompilation.Errors(Probe, migrated)).IsEmpty();
    }

    /// <summary>With の method を method group で使う class への書き換えの不提示</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task With_method_group_blocks_the_fix()
    {
        const string source = """
            using TypeModeling.Domain;

            namespace Probe;

            [Equatable]
            public sealed partial class Box
            {
                public int Size { get; }

                public Box(int size) => Size = size;

                public System.Func<int, Box> Resize() => WithSize;
            }
            """;

        var (_, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            SpecifiedFixes.MigrateEquatableClass,
            Probe
        );

        await Assert.That(failure).IsNotNull().And.Contains("を提示しない");
    }
}
