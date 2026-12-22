using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Diagnostics.UnionNull;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.CodeFixes.Union;
using TypeModeling.Corpus.Tests;
using static TypeModeling.Analyzers.Tests.UnionFixture;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD028 の code fix が、null を扱わない Value の switch 式の最後に null の arm を足すこと</summary>
public sealed class AddNullArmFixTests
{
    private const string Declarations = """
        using System.Runtime.CompilerServices;

        public sealed class Cat { }
        public sealed class Dog { }

        [Union]
        public partial struct Pet
        {
            partial void Case(Cat? value);
            partial void Case(Dog value);
        }

        """;

    private static readonly FixEnvironment Probe = new(
        new CSharpParseOptions(LanguageVersion.CSharp14),
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
        CompilationReferences.Platform,
        [new UnionGenerator().AsSourceGenerator()],
        [new UnionNullAnalyzer()],
        [new AddNullArmFix()]
    );

    /// <summary>arm の後ろの comma の有無と行の分け方を保って、最後に null の arm を足す</summary>
    /// <param name="arms">元の arm</param>
    /// <param name="fixedArms">null の arm を足した arm</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        """

                {
                    Cat c => "cat",
                    Dog d => "dog",
                };
        """,
        """

                {
                    Cat c => "cat",
                    Dog d => "dog",
                    null => throw new global::System.NotImplementedException(),
                };
        """)]
    [Arguments(
        """

                {
                    Cat c => "cat",
                    Dog d => "dog"
                };
        """,
        """

                {
                    Cat c => "cat",
                    Dog d => "dog",
                    null => throw new global::System.NotImplementedException()
                };
        """)]
    [Arguments(
        " { Cat c => \"cat\", Dog d => \"dog\" };",
        " { Cat c => \"cat\", Dog d => \"dog\", null => throw new global::System.NotImplementedException() };")]
    public async Task Null_arm_is_appended_in_the_layout_of_the_arms(string arms, string fixedArms)
    {
        var (migrated, failure) = await CodeFixApplication.Apply(new FixSources(Source(arms), null), SpecifiedFixes.AddNullArm, Probe);

        await Assert.That(failure).IsNull();
        await Assert.That(migrated!.Source).IsEqualTo(Source(fixedArms));
        await Assert.That(Errors(await Run(migrated.Source))).IsEmpty();
    }

    private static string Source(string arms) =>
        Declarations + """
            public static class Use
            {
                public static string Describe(Pet pet) =>
                    pet.Value switch
            """ + arms + """

            }
            """;
}
