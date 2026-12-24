using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.CodeFixes.Union;
using TypeModeling.Corpus.Tests;
using static TypeModeling.Analyzers.Tests.UnionFixture;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD304 の code fix による書き換え
/// 対象: method に付けられない属性を持つ case のコンストラクタと partial void Case の宣言を混ぜた型
/// 書き換え先: 全ての case の宣言を公開のコンストラクタにした union の型</summary>
public sealed partial class UnionMixedFormFixTests
{
    private static readonly FixEnvironment Probe = new(
        new CSharpParseOptions(LanguageVersion.CSharp14),
        new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable
        ),
        CompilationReferences.Platform,
        [new UnionGenerator().AsSourceGenerator()],
        [new UnionPartialConstructorFormAnalyzer()],
        [new MigrateUnionPartialConstructorFormFix()]
    );

    /// <summary>case 型と属性の宣言</summary>
    private const string Declarations = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        public sealed record Cat(string Name);
        public sealed record Dog(string Name);
        public sealed record Bird(string Name);

        [System.AttributeUsage(System.AttributeTargets.Constructor)]
        public sealed class ConstructorOnlyAttribute : System.Attribute;

        [System.AttributeUsage(System.AttributeTargets.Method | System.AttributeTargets.Constructor)]
        public sealed class TracedAttribute : System.Attribute;

        [System.AttributeUsage(System.AttributeTargets.Method)]
        public sealed class MethodOnlyAttribute : System.Attribute;

        """;

    /// <summary>書き換えた Pet を全ての case 型から作って Value で case を分ける利用側</summary>
    private const string Use = """

        internal static class Use
        {
            internal static Pet[] All() => [new Cat("Tama"), new Dog("Pochi")];
            internal static string Name(Pet pet) => pet.Value switch
            {
                Cat cat => cat.Name,
                Dog dog => dog.Name,
                _ => "",
            };
        }
        """;

    /// <summary>コンストラクタと Case の宣言を混ぜた型の全ての case の宣言の属性と変換と Value を保つ union の型への一度の書き換え
    /// 上の版でも同じ union としての compile</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Constructor_with_a_constructor_only_attribute_and_case_methods_become_one_custom_union()
    {
        const string source =
            Declarations
            + """
                [Union]
                public readonly partial struct Pet
                {
                    [ConstructorOnly]
                    public partial Pet(Cat value);

                    /// <summary>犬</summary>
                    [Traced]
                    partial void Case(Dog value);
                }
                """;
        const string expected =
            Declarations
            + """
                [Union]
                public readonly partial struct Pet : IUnion
                {
                    [ConstructorOnly]
                    public Pet(Cat value) => this.Value = value;

                    public static implicit operator Pet(Cat value) => new Pet(value);

                    /// <summary>犬</summary>
                    [Traced]
                    public Pet(Dog value) => this.Value = value;

                    public static implicit operator Pet(Dog value) => new Pet(value);

                    public object? Value { get; }
                }
                """;
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            SpecifiedFixes.MigrateUnionPartialConstructorForm,
            Probe
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(expected);
        await Assert.That(Errors(await Run(migrated.Source + Use))).IsEmpty();
        await Assert
            .That(Errors(await Run(migrated.Source + Use, LanguageVersion.Preview)))
            .IsEmpty();
        var pet = Generate(migrated.Source, LanguageVersion.CSharp14)
            .GetTypeByMetadataName("Probe.Pet")!;
        await Assert.That(AttributesOf(pet, "Dog")).IsEquivalentTo(["TracedAttribute"]);
    }

    /// <summary>コンストラクタに付けられない属性を持つ Case の宣言がある型の書き換えの省略
    /// 理由: 属性の保持の不能</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Case_method_with_a_method_only_attribute_is_left_for_the_user()
    {
        const string source =
            Declarations
            + """
                [Union]
                public readonly partial struct Pet
                {
                    [ConstructorOnly]
                    public partial Pet(Cat value);

                    [MethodOnly]
                    partial void Case(Dog value);
                }
                """;
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(source, null),
            SpecifiedFixes.MigrateUnionPartialConstructorForm,
            Probe
        );

        await Assert.That(migrated).IsNull();
        await Assert.That(failure).Contains("提示しない");
    }

    /// <summary>case 型を引数に取るコンストラクタの属性の名前</summary>
    private static IEnumerable<string> AttributesOf(INamedTypeSymbol union, string caseType) =>
        union
            .InstanceConstructors.Single(constructor =>
                constructor.Parameters is [{ Type.Name: var name }] && name == caseType
            )
            .GetAttributes()
            .Select(attribute => attribute.AttributeClass!.Name);
}
