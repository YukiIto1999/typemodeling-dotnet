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

/// <summary>TYPMOD304 の code fix による partial コンストラクタの case の partial void Case の宣言への書き換え</summary>
public sealed class UnionPartialConstructorFormFixTests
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

    /// <summary>文書化の comment と行の comment と属性を持つ partial コンストラクタの case の Pet</summary>
    private const string CommentedCasesSource = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        public sealed record Cat(string Name);
        public sealed record Dog(string Name);

        [Union]
        public readonly partial struct Pet
        {
            /// <summary>猫</summary>
            public partial Pet(Cat value);

            // 犬
            [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0001")]
            public partial Pet(Dog value);
        }
        """;

    /// <summary>文書化の comment・行の comment・属性を保つ全ての case の書き換え
    /// 書き換えた宣言の同じ union としての compile</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Every_case_constructor_becomes_a_case_method_keeping_comments_and_attributes()
    {
        const string expected = """
            using System.Runtime.CompilerServices;

            namespace Probe;

            public sealed record Cat(string Name);
            public sealed record Dog(string Name);

            [Union]
            public readonly partial struct Pet
            {
                /// <summary>猫</summary>
                partial void Case(Cat value);

                // 犬
                [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0001")]
                partial void Case(Dog value);
            }
            """;

        var (migrated, failure) = await CodeFixApplication.Apply(
            new FixSources(CommentedCasesSource, null),
            SpecifiedFixes.MigrateUnionPartialConstructorForm,
            Probe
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
                                internal static Pet FromCat() => new Cat("Tama");
                                internal static string Name(Pet pet) => pet.Value switch
                                {
                                    Cat cat => cat.Name,
                                    Dog dog => dog.Name,
                                };
                            }
                            """
                    )
                )
            )
            .IsEmpty();
    }
}
