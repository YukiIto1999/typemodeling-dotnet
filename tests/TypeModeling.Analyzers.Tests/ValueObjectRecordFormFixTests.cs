using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Generation.ValueObject;
using TypeModeling.CodeFixes.ValueObject;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD305 の code fix による [ValueObject&lt;T&gt;] の record の [ValueObject] の sealed partial class への書き換え</summary>
public sealed class ValueObjectRecordFormFixTests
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
                typeof(TypeModeling.Domain.ResultMapping).Assembly.Location
            ),
        ],
        [new ValueObjectGenerator().AsSourceGenerator()],
        [new ValueObjectRecordFormAnalyzer()],
        [new MigrateValueObjectRecordFormFix()]
    );

    private const string RecordLibrary = """
        using TypeModeling.Domain;

        namespace Library;

        /// <summary>商品の符号</summary>
        [ValueObject<string>]
        [System.Diagnostics.DebuggerDisplay("{Value}")]
        public sealed partial record ProductCode
        {
            /// <summary>符号の長さの上限</summary>
            public const int MaximumLength = 8;

            /// <summary>符号の検証</summary>
            /// <param name="raw">検証していない符号</param>
            /// <returns>検証した符号か失敗の理由</returns>
            private static Result<string, string> Parse(string raw) =>
                raw.Length is > 0 and <= MaximumLength ? Result.Succeeded(raw) : Result.Failed("長さが範囲の外");

            /// <summary>先頭の文字</summary>
            public char Head => Value[0];
        }
        """;

    private const string RecordUse = """
        using Library;
        using TypeModeling.Domain;

        namespace Probe;

        internal static class Use
        {
            internal static Result<ProductCode, string> Read(string raw) => ProductCode.Create(raw);

            internal static ProductCode Copy(ProductCode code) => code with { };
        }
        """;

    private const string ClassLibrary = """
        using TypeModeling.Domain;

        namespace Library;

        /// <summary>商品の符号</summary>
        [ValueObject]
        [System.Diagnostics.DebuggerDisplay("{Value}")]
        public sealed partial class ProductCode
        {
            /// <summary>符号の長さの上限</summary>
            public const int MaximumLength = 8;

            /// <summary>外部表現の検証を経た値オブジェクトの構築</summary>
            /// <param name="raw">検証していない外部表現</param>
            /// <returns>検証に成功した値オブジェクトまたは検証の理由を持つ失敗</returns>
            public static Result<ProductCode, string> Parse(string raw) => Validate(raw).Map(validated => new ProductCode(validated));

            /// <summary>符号の検証</summary>
            /// <param name="raw">検証していない符号</param>
            /// <returns>検証した符号か失敗の理由</returns>
            private static Result<string, string> Validate(string raw) =>
                raw.Length is > 0 and <= MaximumLength ? Result.Succeeded(raw) : Result.Failed("長さが範囲の外");

            /// <summary>先頭の文字</summary>
            public char Head => Value[0];
        }
        """;

    private const string ClassUse = """
        using Library;
        using TypeModeling.Domain;

        namespace Probe;

        internal static class Use
        {
            internal static Result<ProductCode, string> Read(string raw) => ProductCode.Parse(raw);

            internal static ProductCode Copy(ProductCode code) => code;
        }
        """;

    private const string PartialRecords = """
        using TypeModeling.Domain;

        namespace Probe;

        [TypeModeling.Domain.ValueObject<int>]
        public sealed partial record class Quantity
        {
            private static Result<int, string> Parse(int value) => value >= 0 ? Result.Succeeded(value) : Result.Failed("負");

            private static bool Validate(int value) => value >= 0;
        }

        public sealed partial record Quantity;

        internal static class Use
        {
            internal static Result<Quantity, string> Read(int raw) => Quantity.Create(raw: raw);
        }
        """;

    private const string PartialClasses = """
        using TypeModeling.Domain;

        namespace Probe;

        [TypeModeling.Domain.ValueObject]
        public sealed partial class Quantity
        {
            public static Result<Quantity, string> Parse(int raw) => Validate2(raw).Map(validated => new Quantity(validated));

            private static Result<int, string> Validate2(int value) => value >= 0 ? Result.Succeeded(value) : Result.Failed("負");

            private static bool Validate(int value) => value >= 0;
        }

        public sealed partial class Quantity { }

        internal static class Use
        {
            internal static Result<Quantity, string> Read(int raw) => Quantity.Parse(raw: raw);
        }
        """;

    /// <summary>属性・文書化の comment・他の member を保つ class への書き換え
    /// 旧い Parse を包む Parse の追加
    /// 別の project の Create と with 式の書き換え</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Record_becomes_class_and_other_project_uses_parse()
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(RecordUse, RecordLibrary),
            SpecifiedFixes.MigrateValueObjectRecordForm,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Library).IsEqualTo(ClassLibrary);
        await Assert.That(migrated.Source).IsEqualTo(ClassUse);
        await Assert.That(FixCompilation.Errors(Probe, migrated)).IsEmpty();
    }

    /// <summary>名前の重なる Validate・修飾した属性・record class・本体の無い別の partial の宣言・文書化の無い Parse の書き換え</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Every_partial_declaration_becomes_a_class_and_the_old_parse_takes_a_free_name()
    {
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(PartialRecords, null),
            SpecifiedFixes.MigrateValueObjectRecordForm,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(PartialClasses);
        await Assert.That(FixCompilation.Errors(Probe, migrated)).IsEmpty();
    }
}
