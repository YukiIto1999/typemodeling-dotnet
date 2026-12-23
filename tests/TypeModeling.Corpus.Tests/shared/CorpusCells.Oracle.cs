using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>差分の oracle のセルの作り方</summary>
internal static partial class CorpusCells
{
    private static Cell? Oracle(
        Compiler compiler,
        Capability capability,
        CorpusCase @case,
        string formId
    )
    {
        var version = SupportRange.LanguageVersions[^1];
        if (
            !ProvidedByLanguage(capability, formId)
            || SupportRange.MaximumLanguageVersion(compiler) < version
            || version < @case.Requires
            || @case.SectionFor(formId, version) is not { } section
            || NamesLibrary(@case, section)
        )
        {
            return null;
        }

        var nullable = Written(capability, @case, section) >= LanguageVersion.CSharp8;
        var semantics = new CellExpectation.Semantics(
            [
                .. @case
                    .ExpectationsFor(section, nullable)
                    .Where(expectation => CorpusHost.IsLanguageDiagnostic(expectation.Id)),
            ],
            @case.PrintsFor(section),
            new HashSet<string>()
        );
        var key =
            $"corpus:{compiler}:{capability.Id}/{@case.Name}/{@case.Label(section)}@{version}/{OracleRuntime}/oracle";
        return new Cell(
            key,
            @case,
            section,
            version,
            OracleRuntime,
            new CellExpectation.Reference(semantics)
        )
        {
            Nullable = nullable,
        };
    }

    /// <summary>言語が C# 15 と net11.0 で形を提供するか</summary>
    /// <param name="capability">能力</param>
    /// <param name="formId">形</param>
    /// <returns>その組を覆う帯が形を ByLanguage で提供するなら true</returns>
    public static bool ProvidedByLanguage(Capability capability, string formId) =>
        capability.Bands.Any(band =>
            band.Provision is Provision.ByLanguage language
            && language.Form.Id == formId
            && band.Covers(SupportRange.LanguageVersions[^1], OracleRuntime)
        );

    /// <summary>oracle に置く source が TypeModeling の名前空間を名指すか generator の case の宣言を書くか</summary>
    /// <remarks>
    /// それらの節の言語だけの oracle を作らずライブラリを参照する前方互換のセルによる確認
    /// 理由: ライブラリの型か generator と結んで意味を持つ節
    /// generator の case の宣言の本体の無い partial void Case(T value) の method
    /// </remarks>
    /// <param name="case">case</param>
    /// <param name="section">言語の形の節</param>
    /// <returns>shared(言語の shared があればそれ)か節か別の assembly のどれかが名指すか宣言を書くときの true</returns>
    private static bool NamesLibrary(CorpusCase @case, FormSection section) =>
        new[] { @case.LanguageShared ?? @case.Shared, section.Text, section.Library ?? "" }.Any(
            source =>
                Microsoft
                    .CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(source)
                    .GetRoot()
                    .DescendantNodes()
                    .Any(node =>
                        node switch
                        {
                            IdentifierNameSyntax name => name.Identifier.ValueText
                                == "TypeModeling",
                            MethodDeclarationSyntax
                            {
                                Identifier.ValueText: "Case",
                                Body: null,
                                ExpressionBody: null
                            } method => method.Modifiers.Any(modifier =>
                                modifier.ValueText == "partial"
                            ),
                            _ => false,
                        }
                    )
        );
}
