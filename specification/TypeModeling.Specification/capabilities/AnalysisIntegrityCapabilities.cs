namespace TypeModeling.Specification;

/// <summary>分析の取り付けの能力</summary>
public static partial class AnalysisIntegrityCapabilities
{
    /// <summary>全ての C# の project への analyzer の取り付け</summary>
    public static readonly Capability AnalyzerAttachment = new(
        "AnalysisIntegrity.AnalyzerAttachment"
    )
    {
        Group = Group.AnalysisIntegrity,
        Aspect = Aspect.Analysis,
        References =
        [
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.lint.tool"),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.lint.tool.intro"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.lint.tool.activation"
            ),
        ],
        Semantics = "道具の名前を持つ lint は、その道具が動くときにだけ確かめられる",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                AnalysisPropsForm,
                "道具が動かない build を許さない。checkout に analyzer が無い、analyzer を止めた、project に analyzer が届かない build を error にする",
                "C# の網羅と形の約束の多くは TypeModeling の analyzer が確かめるので、analyzer が動かない build は約束を黙って失う"
            )
            {
                EnforcedBy =
                [
                    Diagnostics.AnalyzerProjectMissing,
                    Diagnostics.AnalyzersDisabled,
                    Diagnostics.AnalyzerNotAttached,
                ],
            }
        ),
        Verifications = [Verification.BuildIntegration],
    };

    /// <summary>solution の全ての project への取り込み</summary>
    public static readonly Capability SolutionCoverage = new("AnalysisIntegrity.SolutionCoverage")
    {
        Group = Group.AnalysisIntegrity,
        Aspect = Aspect.Analysis,
        LibraryRationale =
            "Directory.Build.props の届かない場所の project と、その project が参照でたどる project は analyzer を持たない。solution の build が全ての project への取り込みを確かめる",
        Semantics =
            "solution が build する全ての C# の project と、その参照でたどる project は TypeModeling の分析を受ける",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(SolutionTargetsForm)
            {
                EnforcedBy = [Diagnostics.AnalysisPropsNotImported],
            }
        ),
        Verifications = [Verification.BuildIntegration],
    };

    /// <summary>対応するコンパイラの下限</summary>
    public static readonly Capability SupportedCompiler = new("AnalysisIntegrity.SupportedCompiler")
    {
        Group = Group.AnalysisIntegrity,
        Aspect = Aspect.Analysis,
        LibraryRationale =
            "Roslyn 4.14 より古いコンパイラは analyzer と generator を読み込まず、分析と生成が黙って欠ける",
        Semantics =
            "TypeModeling を使う build は、analyzer と generator を読み込める版のコンパイラで動く",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(AnalysisPropsForm)
            {
                EnforcedBy = [Diagnostics.CompilerBelowSupportRange],
            }
        ),
        Verifications = [Verification.BuildIntegration],
    };

    private static Form AnalysisPropsForm =>
        new(
            "AnalysisProps",
            "Directory.Build.props の <Import Project=\"../typemodeling-dotnet/TypeModeling.Analysis.props\" />",
            LanguageVersion.CSharp73
        );

    private static Form SolutionTargetsForm =>
        new(
            "SolutionTargets",
            "Directory.Solution.targets の <Import Project=\"../typemodeling-dotnet/TypeModeling.Solution.targets\" />",
            LanguageVersion.CSharp73
        );
}
