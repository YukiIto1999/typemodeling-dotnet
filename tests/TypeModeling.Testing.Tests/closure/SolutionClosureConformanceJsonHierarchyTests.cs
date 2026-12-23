using TUnit.Core;
using TypeModeling.Specification;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>class と generic の基底に対する json 多相の登録の検証</summary>
[Verifies(typeof(TestingCapabilities), nameof(TestingCapabilities.JsonDerivedTypeRegistration))]
public sealed class SolutionClosureConformanceJsonHierarchyTests
{
    /// <summary>class を基底にする json 多相の、基底の連鎖を辿った未登録の派生の報告</summary>
    /// <returns>class 基底の json 多相の検証の完了</returns>
    /// <remarks>具象の基底そのもの、無関係の具象型、抽象の中間型、他の interface も実装する登録済みの派生は報告しない</remarks>
    [Test]
    public async Task An_unregistered_indirect_subtype_of_a_json_polymorphic_class_is_reported()
    {
        const string assemblyName = "JsonClassHierarchyFixture";
        var assembly = DynamicFixtureCompiler.Compile(
            """
            using System;
            using System.Text.Json.Serialization;

            namespace DynamicFixtures;

            [JsonPolymorphic]
            [JsonDerivedType(typeof(Registered), "registered")]
            public class JsonRoot;

            [JsonPolymorphic]
            [JsonDerivedType(typeof(Registered), "registered")]
            public interface IShape;

            public abstract class Middle : JsonRoot;

            public sealed class Registered : Middle, IShape, IDisposable
            {
                public void Dispose() { }
            }

            public sealed class Missing : Middle;

            public sealed class Unrelated;
            """,
            assemblyName
        );

        var violations = SolutionClosureConformance.ClosedHierarchyViolations(
            SolutionClosureConformanceHierarchyTests.Closure(assembly)
        );

        await Assert
            .That(violations)
            .IsEquivalentTo([
                $"base DynamicFixtures.JsonRoot (assembly {assemblyName}, source project fixtures/{assemblyName}.csproj) "
                    + $"<- unregistered subtype DynamicFixtures.Missing (assembly {assemblyName}, "
                    + $"source project fixtures/{assemblyName}.csproj)",
            ]);
    }

    /// <summary>generic な json 多相の基底の、型引数つきの基底を持つ未登録の派生の報告</summary>
    /// <returns>generic な json 多相の検証の完了</returns>
    [Test]
    public async Task An_unregistered_subtype_of_a_generic_json_polymorphic_base_is_reported()
    {
        const string assemblyName = "JsonGenericHierarchyFixture";
        var assembly = DynamicFixtureCompiler.Compile(
            """
            using System.Text.Json.Serialization;

            namespace DynamicFixtures;

            [JsonPolymorphic]
            [JsonDerivedType(typeof(IntVariant), "int")]
            public abstract class GenericBase<TValue>;

            public sealed class IntVariant : GenericBase<int>;

            public sealed class TextVariant : GenericBase<string>;

            public sealed class Plain;
            """,
            assemblyName
        );

        var violations = SolutionClosureConformance.ClosedHierarchyViolations(
            SolutionClosureConformanceHierarchyTests.Closure(assembly)
        );

        await Assert
            .That(violations)
            .IsEquivalentTo([
                $"base DynamicFixtures.GenericBase`1 (assembly {assemblyName}, source project fixtures/{assemblyName}.csproj) "
                    + $"<- unregistered subtype DynamicFixtures.TextVariant (assembly {assemblyName}, "
                    + $"source project fixtures/{assemblyName}.csproj)",
            ]);
    }
}
