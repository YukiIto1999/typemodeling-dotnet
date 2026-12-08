using TUnit.Core;
using static TypeModeling.Analyzers.Tests.ExhaustivenessAssertions;

namespace TypeModeling.Analyzers.Tests;

/// <summary>型と同じ名前の member や局所変数がある位置での、閉じた型の網羅</summary>
/// <remarks>型と同じ名前の property を持つ型(C# の Color Color)の中でも、型の名前は型に結ばれる</remarks>
public sealed class TypeNameCollisionTests
{
    /// <summary>型と同じ名前の property を持つ型の中での、閉じた enum の網羅</summary>
    [Test]
    public Task A_closed_enum_is_exhaustive_next_to_a_property_of_the_same_name() =>
        AssertExhaustive(
            """
            using TypeModeling.Domain;

            namespace Probe;

            [Closed]
            internal enum Stage { A, B }

            internal sealed record Op
            {
                public Stage Stage { get; } = Stage.A;

                private static int Of(Stage s) => s switch
                {
                    Stage.A => 1,
                    Stage.B => 2,
                };
            }
            """
        );

    /// <summary>型と同じ名前の property を持つ型の中での、閉じた class の網羅</summary>
    [Test]
    public Task A_closed_class_is_exhaustive_next_to_a_property_of_the_same_name() =>
        AssertExhaustive(
            """
            using TypeModeling.Domain;

            namespace Probe;

            [Closed]
            public abstract record Endpoint
            {
                private Endpoint() { }
                public sealed record Http : Endpoint;
                public sealed record Queue : Endpoint;
            }

            internal sealed record Integration
            {
                public Endpoint Endpoint { get; } = new Endpoint.Http();

                private static int Of(Endpoint endpoint) => endpoint switch
                {
                    Endpoint.Http => 1,
                    Endpoint.Queue => 2,
                };
            }
            """
        );

    /// <summary>型と同じ名前の field、parameter、局所変数がある位置での、閉じた型の網羅</summary>
    [Test]
    public Task Closed_types_are_exhaustive_where_a_field_parameter_or_local_shares_their_name() =>
        AssertExhaustive(
            """
            using TypeModeling.Domain;

            namespace Probe;

            [Closed]
            internal enum Stage { A, B }

            [Closed]
            public abstract record Endpoint
            {
                private Endpoint() { }
                public sealed record Http : Endpoint;
                public sealed record Queue : Endpoint;
            }

            internal sealed class Holder
            {
                private readonly Stage Stage = Stage.A;

                internal int OfField() => Stage switch
                {
                    Stage.A => 1,
                    Stage.B => 2,
                };

                internal static int OfParameter(Endpoint Endpoint) => Endpoint switch
                {
                    Endpoint.Http => 1,
                    Endpoint.Queue => 2,
                };

                internal static int OfLocal(Stage stage, Endpoint endpoint)
                {
                    var Stage = stage;
                    var Endpoint = endpoint;
                    return (Stage, Endpoint) switch
                    {
                        (Stage.A, Endpoint.Http) => 1,
                        (Stage.A, Endpoint.Queue) => 2,
                        (Stage.B, _) => 3,
                    };
                }
            }
            """
        );

    /// <summary>file に閉じた、型と同じ名前の property を持つ型の中での、閉じた型の網羅</summary>
    [Test]
    public Task File_local_closed_types_are_exhaustive_next_to_a_property_of_the_same_name() =>
        AssertExhaustive(
            """
            using TypeModeling.Domain;

            namespace Probe;

            [Closed]
            file enum Stage { A, B }

            [Closed]
            file abstract record Endpoint
            {
                private Endpoint() { }
                public sealed record Http : Endpoint;
                public sealed record Queue : Endpoint;
            }

            file sealed record Op
            {
                public Stage Stage { get; } = Stage.A;
                public Endpoint Endpoint { get; } = new Endpoint.Http();

                private static int Of(Stage stage, Endpoint endpoint) => (stage, endpoint) switch
                {
                    (Stage.A, Endpoint.Http) => 1,
                    (Stage.A, Endpoint.Queue) => 2,
                    (Stage.B, _) => 3,
                };
            }
            """
        );
}
