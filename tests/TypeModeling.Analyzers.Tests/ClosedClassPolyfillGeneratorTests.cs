using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Analyzers.Generation.ClosedClass;

namespace TypeModeling.Analyzers.Tests;

/// <summary>C# 15 の closed の宣言に要る属性の compiler が見つけられないときだけの追加</summary>
/// <remarks>実行環境の .NET 10 の BCL にある CompilerFeatureRequiredAttribute と無い IsClosedTypeAttribute</remarks>
public sealed class ClosedClassPolyfillGeneratorTests
{
    /// <summary>検査対象の assembly 名</summary>
    private const string ConsumerName = "closed-polyfill-consumer";

    /// <summary>検査対象を friend にする assembly の属性</summary>
    private const string Friend =
        $"[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"{ConsumerName}\")]\n";

    /// <summary>閉じた class の宣言</summary>
    private const string ClosedShape = """
        public closed class Shape { }
        public sealed class Circle : Shape { }
        """;

    /// <summary>friend の assembly が generator から得た写しを持つときの閉じた class の build</summary>
    /// <remarks>InternalsVisibleTo で見えても compiler の使わない Embedded 属性の付いた写し</remarks>
    [Test]
    public async Task A_friend_with_its_own_generated_copy_does_not_hide_the_missing_attribute()
    {
        var friend = Library(Friend + "namespace Base;\n" + ClosedShape);

        var (compilation, added) = Generate(ClosedShape, friend);

        await Assert.That(added).Contains("class IsClosedTypeAttribute");
        await Assert.That(Errors(compilation)).IsEmpty();
    }

    /// <summary>見える写しを持つ参照先が二つあるときの閉じた class の build</summary>
    /// <param name="accessibility">参照先の写しの可視性</param>
    /// <remarks>参照先のどの写しを使うかを決められない compiler</remarks>
    [Test]
    [Arguments("internal")]
    [Arguments("public")]
    public async Task Copies_in_two_references_do_not_leave_the_attribute_ambiguous(
        string accessibility
    )
    {
        var (compilation, added) = Generate(
            ClosedShape,
            Library(Friend + Copy(accessibility)),
            Library(Friend + Copy(accessibility))
        );

        await Assert.That(added).Contains("class IsClosedTypeAttribute");
        await Assert.That(Errors(compilation)).IsEmpty();
    }

    /// <summary>写しを持つ参照先に extern alias しか無いときの閉じた class の build</summary>
    [Test]
    public async Task A_copy_behind_an_extern_alias_does_not_hide_the_missing_attribute()
    {
        var (compilation, added) = Generate(
            ClosedShape,
            Library(Copy("public")).WithAliases(["Aliased"])
        );

        await Assert.That(added).Contains("class IsClosedTypeAttribute");
        await Assert.That(Errors(compilation)).IsEmpty();
    }

    /// <summary>compiler が使える写しが一つに決まるときの追加の無い build</summary>
    /// <param name="accessibility">参照先の写しの可視性</param>
    [Test]
    [Arguments("internal")]
    [Arguments("public")]
    public async Task Nothing_is_added_when_one_reference_has_a_usable_copy(string accessibility)
    {
        var (compilation, added) = Generate(ClosedShape, Library(Friend + Copy(accessibility)));

        await Assert.That(added).IsEmpty();
        await Assert.That(Errors(compilation)).IsEmpty();
    }

    /// <summary>自分の source に写しがあるときの追加の無い build</summary>
    [Test]
    public async Task Nothing_is_added_when_the_project_declares_the_attribute()
    {
        var (compilation, added) = Generate(ClosedShape + "\n" + Copy("internal"));

        await Assert.That(added).IsEmpty();
        await Assert.That(Errors(compilation)).IsEmpty();
    }

    /// <summary>BCL にある属性の写しを friend の assembly も持つときのその属性の追加の無い build</summary>
    [Test]
    public async Task The_runtime_attribute_wins_over_a_copy_in_a_friend()
    {
        var friend = Library(
            Friend
                + """
                namespace System.Runtime.CompilerServices
                {
                    internal sealed class CompilerFeatureRequiredAttribute(string featureName) : Attribute
                    {
                        public string FeatureName { get; } = featureName;
                    }
                }
                """
        );

        var (compilation, added) = Generate(ClosedShape, friend);

        await Assert.That(added).DoesNotContain("class CompilerFeatureRequiredAttribute");
        await Assert.That(Errors(compilation)).IsEmpty();
    }

    /// <summary>手で書いた IsClosedTypeAttribute の写し</summary>
    /// <param name="accessibility">写しの可視性</param>
    /// <returns>属性の宣言</returns>
    private static string Copy(string accessibility) => $$"""
        namespace System.Runtime.CompilerServices
        {
            {{accessibility}} sealed class IsClosedTypeAttribute : Attribute { }
        }
        """;

    /// <summary>参照する assembly の構築</summary>
    /// <param name="source">assembly の C# source</param>
    /// <returns>検査対象から参照する metadata</returns>
    private static PortableExecutableReference Library(string source)
    {
        var (compilation, _) = Generate($"closed-polyfill-library-{Guid.NewGuid():N}", source, []);
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success)
            throw new InvalidOperationException(
                string.Join(Environment.NewLine, result.Diagnostics)
            );

        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    /// <summary>検査対象の compilation と generator が足した source</summary>
    /// <param name="source">検査対象の C# source</param>
    /// <param name="references">追加で参照する assembly</param>
    /// <returns>生成 source を含む compilation と足した source の連結</returns>
    private static (Compilation Compilation, string Added) Generate(
        string source,
        params MetadataReference[] references
    ) => Generate(ConsumerName, source, references);

    /// <summary>generator を通した compilation の構築</summary>
    /// <param name="name">assembly 名</param>
    /// <param name="source">C# source</param>
    /// <param name="references">追加で参照する assembly</param>
    /// <returns>生成 source を含む compilation と足した source の連結</returns>
    private static (Compilation Compilation, string Added) Generate(
        string name,
        string source,
        MetadataReference[] references
    )
    {
        var parseOptions = new CSharpParseOptions((LanguageVersion)1500);
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source, parseOptions)],
            CompilationReferences.Platform.AddRange(references),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        CSharpGeneratorDriver
            .Create(
                [new ClosedClassPolyfillGenerator().AsSourceGenerator()],
                parseOptions: parseOptions
            )
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _);
        return (
            generated,
            string.Join(
                Environment.NewLine,
                generated.SyntaxTrees.Skip(1).Select(tree => tree.ToString())
            )
        );
    }

    /// <summary>出力までに compiler が報告する error</summary>
    /// <param name="compilation">検査対象の compilation</param>
    /// <returns>error の文</returns>
    private static IEnumerable<string> Errors(Compilation compilation) =>
        compilation
            .Emit(Stream.Null)
            .Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString());
}
