using TUnit.Core;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>参照型の union への照合の書き換え</summary>
public sealed partial class UnionValueAccessFixTests
{
    private const string ClassDeclarations = """
        using System.Runtime.CompilerServices;

        public sealed class Circle { }

        public readonly struct Square { }

        [Union]
        public sealed class Shape : IUnion
        {
            public Shape(Circle value) { Value = value; }

            public Shape(Square value) { Value = value; }

            public object? Value { get; }
        }

        """;

    /// <summary>参照型の union への型の照合での null を取りうる対象からの ?.Value での Value の読み取り</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Type_patterns_on_reference_union_read_value_conditionally()
    {
        const string source =
            ClassDeclarations
            + """
                public static class Use
                {
                    public static string Describe(Shape shape) =>
                        shape switch
                        {
                            Circle => "circle",
                            Square => "square",
                            _ => "none",
                        };

                    public static bool IsCircle(Shape shape) => shape is Circle;
                }
                """;
        const string expected =
            ClassDeclarations
            + """
                public static class Use
                {
                    public static string Describe(Shape shape) =>
                        shape?.Value switch
                        {
                            Circle => "circle",
                            Square => "square",
                            _ => "none",
                        };

                    public static bool IsCircle(Shape shape) => shape?.Value is Circle;
                }
                """;

        await AssertFixed(source, expected, SpecifiedFixes.AddUnionValueAccess);
    }

    /// <summary>参照型の union への { Value: p } の ?.Value への p の照合への書き換え</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Value_property_pattern_on_reference_union_reads_value_conditionally()
    {
        const string source =
            ClassDeclarations
            + """
                public static class Use
                {
                    public static string Describe(Shape shape) => shape is { Value: Square or Circle } ? "shape" : "";
                }
                """;
        const string expected =
            ClassDeclarations
            + """
                public static class Use
                {
                    public static string Describe(Shape shape) => shape?.Value is Square or Circle ? "shape" : "";
                }
                """;

        await AssertFixed(source, expected, SpecifiedFixes.UseUnionValueExpression);
    }
}
