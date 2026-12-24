using TypeModeling.Specification;

namespace TypeModeling.Specification.Tests;

/// <summary>規則を一つも破らない最小の仕様とその部品</summary>
internal static class Sample
{
    /// <summary>参照の文書</summary>
    public static readonly Source Reference = new(
        "sample",
        "Sample",
        new Origin.GitHubFile("owner/sample", "main", "sample.md", Outline.MarkdownHeadings)
    );

    /// <summary>参照の文書の節の一覧</summary>
    public static readonly SectionList Snapshot = SectionList.Parse(
        "# location: https://example.invalid/sample.md\n# revision: 0123456789abcdef\n\nmapped\tMapped\r\nexcluded\tExcluded\n"
    );

    /// <summary>能力に写る節</summary>
    public static readonly SectionRef Mapped = new(Reference, "mapped");

    /// <summary>除外する節</summary>
    public static readonly SectionRef Excluded = new(Reference, "excluded");

    /// <summary>ライブラリの形の意味を守る診断</summary>
    public static readonly DiagnosticSpec Enforcing = new("TYPMOD901", "enforce")
    {
        Mechanism = DiagnosticMechanism.Analyzer,
        DefaultLevel = DiagnosticLevel.Error,
        Lifecycle = new Lifecycle.Shipped("1.0.0"),
    };

    /// <summary>言語の形への移行を提案する診断</summary>
    public static readonly DiagnosticSpec Suggesting = new("TYPMOD902", "suggest")
    {
        Mechanism = DiagnosticMechanism.Analyzer,
        DefaultLevel = DiagnosticLevel.Info,
        Lifecycle = new Lifecycle.Unshipped(),
    };

    /// <summary>ライブラリの形を言語の形へ移す code fix</summary>
    public static readonly CodeFixSpec Migrating = new("Sample.Migrate", "migrate")
    {
        Fixes = [Suggesting],
    };

    /// <summary>C# 7.3〜14 の形</summary>
    public static readonly Form LibraryForm = new(
        "library",
        "[Union] partial struct U;",
        LanguageVersion.CSharp73
    );

    /// <summary>C# 15 の形</summary>
    public static readonly Form LanguageForm = new(
        "language",
        "union U(A, B);",
        LanguageVersion.CSharp15
    );

    /// <summary>ライブラリの形から言語の形への移行</summary>
    public static readonly Migration LibraryToLanguage = new(LibraryForm, LanguageForm, Migrating);

    /// <summary>C# 15 で言語へ移る能力</summary>
    public static readonly Capability Declaration = new("Union.Declaration")
    {
        Group = Group.Union,
        Aspect = Aspect.Declaration,
        References = [Mapped],
        Semantics = "union を宣言する",
        Bands =
        [
            new(
                LanguageVersion.CSharp73,
                LanguageVersion.CSharp14,
                new Provision.ByLibrary(LibraryForm) { EnforcedBy = [Enforcing] }
            ),
            new(
                LanguageVersion.CSharp15,
                LanguageVersion.CSharp15,
                new Provision.ByLanguage(LanguageForm)
            ),
        ],
        Migrations = [LibraryToLanguage],
        Verifications = [Verification.Corpus],
    };

    /// <summary>規則を一つも破らない仕様</summary>
    public static readonly SpecificationModel Model = new(
        [Place(Declaration)],
        [
            new("SampleDiagnostics", "Enforcing", Enforcing),
            new("SampleDiagnostics", "Suggesting", Suggesting),
        ],
        [new("SampleCodeFixes", "Migrating", Migrating)],
        [new("SampleSources", "Reference", Reference)],
        new Dictionary<Source, SectionList?> { [Reference] = Snapshot },
        [new(Excluded, ExclusionKind.NotNormative, "対象外")]
    );

    /// <summary>能力の群と ID が示す置き場への配置</summary>
    /// <param name="capability">能力</param>
    /// <returns>置き場と能力</returns>
    public static Entry<Capability> Place(Capability capability) =>
        new(
            $"{capability.Group}Capabilities",
            capability.Id[(capability.Id.IndexOf('.', StringComparison.Ordinal) + 1)..],
            capability
        );

    /// <summary>能力だけを変えた仕様</summary>
    /// <param name="change">能力の変え方</param>
    /// <returns>仕様</returns>
    public static SpecificationModel WithCapability(Func<Capability, Capability> change) =>
        Model with
        {
            Capabilities = [Place(change(Declaration))],
        };

    /// <summary>移行と移行だけが使う code fix と診断を除き能力を変えた仕様</summary>
    /// <param name="change">移行を除いた能力の変え方</param>
    /// <returns>仕様</returns>
    public static SpecificationModel WithoutMigration(Func<Capability, Capability> change) =>
        Model with
        {
            Capabilities = [Place(change(Declaration with { Migrations = [] }))],
            Diagnostics = [.. Model.Diagnostics.Where(entry => entry.Value != Suggesting)],
            CodeFixes = [],
        };

    /// <summary>撤去した形</summary>
    public static readonly Form Retired = new(
        "retired",
        "[OldUnion] partial struct U;",
        LanguageVersion.CSharp73
    );

    /// <summary>撤去した形の宣言を示す診断</summary>
    public static readonly DiagnosticSpec RetiredReport = new("TYPMOD903", "retired")
    {
        Mechanism = DiagnosticMechanism.Analyzer,
        DefaultLevel = DiagnosticLevel.Error,
        Lifecycle = new Lifecycle.Unshipped(),
    };

    /// <summary>全ての言語の版を覆う一つの帯</summary>
    /// <param name="provision">提供の仕方</param>
    /// <returns>帯</returns>
    public static Band Whole(Provision provision) =>
        new(LanguageVersion.CSharp73, LanguageVersion.CSharp15, provision);
}
