using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Facts;
using TypeModeling.Corpus.Tests;

namespace TypeModeling.Analyzers.Tests;

/// <summary>Equals が参照で比べる型の判定</summary>
public sealed class ReferenceEqualityTests
{
    private const string Source = """
        using System;
        using TypeModeling.Domain;

        namespace Probe;

        public sealed class Plain { }

        public sealed class Overloading
        {
            public bool Equals(string other) => other.Length == 0;
        }

        public class Overriding
        {
            public override bool Equals(object? other) => other is Overriding;
            public override int GetHashCode() => 0;
        }

        public sealed class Inheriting : Overriding { }

        public sealed class EquatableToItself : IEquatable<EquatableToItself>
        {
            public bool Equals(EquatableToItself? other) => other is not null;
        }

        public sealed class EquatableToText : IEquatable<string>
        {
            public bool Equals(string? other) => other is not null;
        }

        public sealed class WithoutValue
        {
            public WithoutValue(Never never) { }
        }

        public sealed record Person(string Name);

        public interface IContract { }

        [Closed]
        public abstract class ByValue
        {
            public sealed class First : ByValue
            {
                public override bool Equals(object? other) => other is First;
                public override int GetHashCode() => 1;
            }

            public sealed class Impossible : ByValue
            {
                public Impossible(Never never) { }
            }
        }

        [Closed]
        public abstract class PartlyByReference
        {
            public sealed class First : PartlyByReference
            {
                public override bool Equals(object? other) => other is First;
                public override int GetHashCode() => 1;
            }

            public sealed class Second : PartlyByReference { }
        }

        [Closed]
        public abstract class LayeredByValue
        {
            [Closed]
            public abstract class Middle : LayeredByValue
            {
                public sealed class First : Middle
                {
                    public override bool Equals(object? other) => other is First;
                    public override int GetHashCode() => 1;
                }
            }
        }

        [Closed]
        public abstract class LayeredByReference
        {
            [Closed]
            public abstract class Middle : LayeredByReference
            {
                public sealed class First : Middle { }
            }
        }
        """;

    /// <summary>値を持ちうる型の Equals の比べ方の判定</summary>
    /// <param name="name">型の metadata 名</param>
    /// <param name="expected">参照で比べるなら true</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("Probe.Plain", true)]
    [Arguments("Probe.Overloading", true)]
    [Arguments("Probe.EquatableToText", true)]
    [Arguments("Probe.Overriding", false)]
    [Arguments("Probe.Inheriting", false)]
    [Arguments("Probe.EquatableToItself", false)]
    [Arguments("Probe.WithoutValue", false)]
    [Arguments("Probe.Person", false)]
    [Arguments("Probe.IContract", false)]
    [Arguments("System.Object", false)]
    [Arguments("System.String", false)]
    [Arguments("System.Int32", false)]
    [Arguments("System.Action", false)]
    [Arguments("Probe.ByValue", false)]
    [Arguments("Probe.PartlyByReference", true)]
    [Arguments("Probe.LayeredByValue", false)]
    [Arguments("Probe.LayeredByReference", true)]
    public async Task Closed_class_follows_its_cases_and_other_classes_their_equals(
        string name,
        bool expected
    )
    {
        var compilation = CSharpCompilation.Create(
            "Probe",
            [CSharpSyntaxTree.ParseText(Source)],
            [
                .. CompilationReferences.Platform,
                MetadataReference.CreateFromFile(
                    typeof(TypeModeling.Domain.ClosedAttribute).Assembly.Location
                ),
            ],
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable
            )
        );
        var type = compilation.GetTypeByMetadataName(name)!;

        await Assert
            .That(
                compilation
                    .GetDiagnostics()
                    .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            )
            .IsEmpty();
        await Assert
            .That(ReferenceEquality.ComparesByReference(type, compilation))
            .IsEqualTo(expected);
        await Assert
            .That(
                ReferenceEquality.ComparesByReference(
                    compilation.CreateArrayTypeSymbol(type),
                    compilation
                )
            )
            .IsTrue();
    }
}
