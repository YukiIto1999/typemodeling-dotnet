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
/// 対象: method に付けられない属性を持つ case のコンストラクタの型
/// 書き換え先: コンストラクタを保つ union の型</summary>
public sealed class UnionCustomFormFixTests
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

    /// <summary>書き換えた Pet を case 型から作って Value で case を分ける利用側</summary>
    private const string Use = """

        internal static class Use
        {
            internal static Pet FromCat() => new Cat("Tama");
            internal static string Name(Pet pet) => pet.Value switch
            {
                Cat cat => cat.Name,
                Dog dog => dog.Name,
                _ => "",
            };
        }
        """;

    /// <summary>コンストラクタにだけ付けられる属性を持つ case のコンストラクタの Pet</summary>
    private const string ConstructorOnlySource = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        public sealed record Cat(string Name);
        public sealed record Dog(string Name);

        [System.AttributeUsage(System.AttributeTargets.Constructor)]
        public class ConstructorOnlyAttribute : System.Attribute;

        public sealed class DerivedConstructorOnlyAttribute : ConstructorOnlyAttribute;

        [Union]
        public readonly partial struct Pet
        {
            /// <summary>猫</summary>
            [DerivedConstructorOnly]
            public partial Pet(Cat value);

            public partial Pet(Dog value);

            public string Describe() => Value is Cat ? "cat" : "dog";
        }
        """;

    /// <summary>method に付けられない属性を持つコンストラクタがある型のコンストラクタと属性を保つ union の型への書き換え
    /// 上の版でも同じ union としての compile</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Type_with_a_constructor_only_attribute_becomes_a_custom_union_keeping_the_attribute()
    {
        const string expected = """
            using System.Runtime.CompilerServices;

            namespace Probe;

            public sealed record Cat(string Name);
            public sealed record Dog(string Name);

            [System.AttributeUsage(System.AttributeTargets.Constructor)]
            public class ConstructorOnlyAttribute : System.Attribute;

            public sealed class DerivedConstructorOnlyAttribute : ConstructorOnlyAttribute;

            [Union]
            public readonly partial struct Pet : IUnion
            {
                /// <summary>猫</summary>
                [DerivedConstructorOnly]
                public Pet(Cat value) => this.Value = value;

                public static implicit operator Pet(Cat value) => new Pet(value);

                public Pet(Dog value) => this.Value = value;

                public static implicit operator Pet(Dog value) => new Pet(value);

                public object? Value { get; }

                public string Describe() => Value is Cat ? "cat" : "dog";
            }
            """;
        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(ConstructorOnlySource, null),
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
        var attributes = pet
            .InstanceConstructors.Single(constructor =>
                constructor.Parameters is [{ Type.Name: "Cat" }]
            )
            .GetAttributes()
            .Select(attribute => attribute.AttributeClass!.Name);
        await Assert.That(attributes).IsEquivalentTo(["DerivedConstructorOnlyAttribute"]);
    }

    /// <summary>コンストラクタにだけ付けられる属性を持つ case のコンストラクタと IEquatable の Pet</summary>
    private const string LanguageUnionSource = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        public sealed class Cat { }

        [System.AttributeUsage(System.AttributeTargets.Constructor)]
        public sealed class ConstructorOnlyAttribute : System.Attribute;

        [Union]
        public partial struct Pet : System.IEquatable<Pet>
        {
            [ConstructorOnly]
            public partial Pet(Cat? value);

            public bool Equals(Pet other) => Equals(Value, other.Value);
        }
        """;

    /// <summary>C# 15 の文書での case 型からの暗黙の変換の省略
    /// 理由: 言語の union 変換の存在</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Custom_union_in_csharp_15_relies_on_the_language_union_conversion()
    {
        const string expected = """
            using System.Runtime.CompilerServices;

            namespace Probe;

            public sealed class Cat { }

            [System.AttributeUsage(System.AttributeTargets.Constructor)]
            public sealed class ConstructorOnlyAttribute : System.Attribute;

            [Union]
            public partial struct Pet : System.IEquatable<Pet>, IUnion
            {
                [ConstructorOnly]
                public Pet(Cat? value) => this.Value = value;

                public object? Value { get; }

                public bool Equals(Pet other) => Equals(Value, other.Value);
            }
            """;
        var preview = Probe with { ParseOptions = new CSharpParseOptions(LanguageVersion.Preview) };

        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(LanguageUnionSource, null),
            SpecifiedFixes.MigrateUnionPartialConstructorForm,
            preview
        );

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(expected);
        await Assert
            .That(
                Errors(
                    await Run(
                        migrated.Source
                            + """

                            internal static class Use
                            {
                                internal static Pet FromCat() => new Cat();
                            }
                            """,
                        LanguageVersion.Preview
                    )
                )
            )
            .IsEmpty();
    }
}
