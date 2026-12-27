using Microsoft.CodeAnalysis;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using SpecifiedFixes = TypeModeling.Specification.CodeFixes;

namespace TypeModeling.Analyzers.Tests;

/// <summary>複数の宣言に分かれた class への TYPMOD325 の報告の境界</summary>
public sealed partial class EquatableClassFixTests
{
    /// <summary>他の generator の出力の partial class の残る class への報告の無さ</summary>
    /// <returns>照合の完了</returns>
    /// <remarks>record にした宣言と種類の違う class の宣言の混在による compile のエラー</remarks>
    [Test]
    public async Task Part_written_by_another_generator_blocks_the_report()
    {
        var reported = await CodeFixApplication.Reported(
            new FixSources(Box("private bool IsLarge => Size > 10;"), null),
            SpecifiedFixes.MigrateEquatableClass,
            Probe with
            {
                Generators = [.. Probe.Generators, new BoxPart().AsSourceGenerator()],
            }
        );

        await Assert.That(reported).IsEmpty();
    }

    /// <summary>Box に member を足す他の道具の generator</summary>
    private sealed class BoxPart : IIncrementalGenerator
    {
        /// <summary>Box の partial の宣言の出力の登録</summary>
        /// <param name="context">初期化の context</param>
        public void Initialize(IncrementalGeneratorInitializationContext context) =>
            context.RegisterPostInitializationOutput(output =>
                output.AddSource(
                    "Box.Part.g.cs",
                    "namespace Probe { public sealed partial class Box { public int Clone() => 1; } }"
                )
            );
    }
}
