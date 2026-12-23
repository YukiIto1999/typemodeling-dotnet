using System.Globalization;
using System.Runtime.Loader;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static TypeModeling.Analyzers.Tests.UnionFixture;

namespace TypeModeling.Analyzers.Tests;

/// <summary>値型の case の数に対する生成 union の判別子の幅と生成の量</summary>
public sealed partial class UnionStorageSourceTests
{
    /// <summary>判別子の 1 byte の境目の前後の数の値型の case を持つ union の最後の case までの構築と取り出し</summary>
    /// <param name="count">値型の case の数</param>
    [Test]
    [Arguments(254)]
    [Arguments(255)]
    [Arguments(256)]
    public async Task Every_value_type_case_round_trips_across_the_byte_tag_boundary(int count)
    {
        var last = $"S{count - 1}";
        var failures = Execute(
            WideUnion(count)
                + $$"""

                public static class Check
                {
                    public static string Run()
                    {
                        var failures = new System.Collections.Generic.List<string>();
                        var first = new Wide(new S0(1));
                        var final = new Wide(new {{last}}(42));
                        if (!final.HasValue || !(final.Value is {{last}} boxed) || boxed.Mark != 42)
                            failures.Add("Value of the last case");
                        if (!final.TryGetValue(out {{last}} got) || got.Mark != 42)
                            failures.Add("TryGetValue of the last case");
                        if (final.TryGetValue(out S{{count - 2}} _) || final.TryGetValue(out S0 _))
                            failures.Add("TryGetValue of another case on the last case");
                        if (!first.TryGetValue(out S0 head) || head.Mark != 1 || first.TryGetValue(out {{last}} _))
                            failures.Add("TryGetValue on the first case");
                        if (default(Wide).HasValue || default(Wide).Value is not null || default(Wide).TryGetValue(out {{last}} _))
                            failures.Add("default");
                        return string.Join(", ", failures);
                    }
                }
                """
        );

        await Assert.That(failures).IsEmpty();
    }

    /// <summary>値型の case の数の倍化に対する生成 source の量の伸び</summary>
    /// <remarks>case の数の 2 乗に比例する生成での約 4 倍の伸び</remarks>
    [Test]
    public async Task Generated_source_grows_linearly_with_value_type_cases()
    {
        var half = GeneratedSource(WideUnion(128)).Length;
        var full = GeneratedSource(WideUnion(256)).Length;

        await Assert.That((double)full / half).IsLessThan(2.2);
    }

    /// <summary>互いに別の値型の case を持つ union の source</summary>
    /// <param name="count">値型の case の数</param>
    /// <returns>S0 から始まる case 型と union 型 Wide の宣言</returns>
    private static string WideUnion(int count)
    {
        var builder = new StringBuilder("using System.Runtime.CompilerServices;\n\n");
        for (var index = 0; index < count; index++)
            builder.AppendLine(
                CultureInfo.InvariantCulture,
                $"public readonly struct S{index} {{ public S{index}(int mark) => Mark = mark; public int Mark {{ get; }} }}"
            );

        builder
            .AppendLine("[Union]")
            .AppendLine("public readonly partial struct Wide")
            .AppendLine("{");
        for (var index = 0; index < count; index++)
            builder.AppendLine(
                CultureInfo.InvariantCulture,
                $"    partial void Case(S{index} value);"
            );

        return builder.AppendLine("}").ToString();
    }

    /// <summary>生成 source を含めて警告なしで compile した Check.Run の実行結果</summary>
    /// <param name="source">union 型と Check.Run を宣言する source</param>
    /// <returns>Check.Run が返す期待と違った項目
    /// compile か emit の失敗のときは診断</returns>
    private static string Execute(string source)
    {
        var compilation = Generate(source, LanguageVersion.CSharp14);
        var problems = compilation
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .ToArray();
        if (problems.Length > 0)
            return string.Join("\n", problems.Take(5));

        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        if (!emitted.Success)
            return string.Join("\n", emitted.Diagnostics.Take(5));

        image.Position = 0;
        var context = new AssemblyLoadContext("union-storage", isCollectible: true);
        try
        {
            var check = context.LoadFromStream(image).GetType("Check")!.GetMethod("Run")!;
            return (string)check.Invoke(null, null)!;
        }
        finally
        {
            context.Unload();
        }
    }
}
