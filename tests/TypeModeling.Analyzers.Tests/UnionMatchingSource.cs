using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Generation.Union;
using TypeModeling.CodeFixes.Union;
using TypeModeling.Corpus.Tests;

namespace TypeModeling.Analyzers.Tests;

/// <summary>C# 15 の union 宣言の値への照合の移行を試す source と環境</summary>
internal static class UnionMatchingSource
{
    /// <summary>union 宣言を compile できる言語の版と照合の移行の analyzer と code fix</summary>
    internal static readonly FixEnvironment Preview = new(
        new CSharpParseOptions(LanguageVersion.Preview),
        new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable
        ),
        CompilationReferences.Platform,
        [new UnionGenerator().AsSourceGenerator()],
        [new UnionMatchingMigrationAnalyzer()],
        [new MigrateUnionMatchingFix(), new MigrateNestedUnionMatchingFix()]
    );

    /// <summary>Pet を持つ Owner を case にする Party と照合を持つ class の source</summary>
    /// <param name="member">照合を持つ member</param>
    /// <returns>source</returns>
    internal static string Use(string member) => $$"""
        using System;
        using System.Linq;
        using System.Linq.Expressions;
        using System.Threading.Tasks;

        namespace Probe;

        public interface IAnimal { }
        public sealed class Cat : IAnimal { public int Age => 1; }
        public sealed class Dog : IAnimal { }
        public sealed class Shop { }
        public sealed record Size(bool Big, string? Name);
        public union Pet(Cat, Dog);
        public sealed record Owner(Pet Pet, string Name);
        public union Party(Owner, Shop);
        public union Number(int, string);
        public union Flag(bool, string);
        public union Box(Size, string);
        public union Zoo(Cat, Dog, string);
        public sealed record Keeper(Pet Pet);
        public union House(Owner, Keeper);
        public sealed record Tagged(Number Number);
        public union Labeled(Tagged, Shop);
        public union Bits(int, string)
        {
            public void Deconstruct(out bool number, out bool large) => (number, large) = (this is int, this is > 9);
        }
        public sealed record Crate(Bits Bits);
        public union Load(Crate, string);
        public sealed class Site { }
        public sealed record Held(Party Party);
        public union Estate(Held, Site);

        public static class Use
        {
            {{member}}
        }
        """;
}
