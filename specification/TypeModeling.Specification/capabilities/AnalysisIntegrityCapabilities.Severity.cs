namespace TypeModeling.Specification;

/// <summary>診断の重大度の能力</summary>
public static partial class AnalysisIntegrityCapabilities
{
    /// <summary>診断を弱めることの禁止</summary>
    public static readonly Capability UnweakenedDiagnostics = new(
        "AnalysisIntegrity.UnweakenedDiagnostics"
    )
    {
        Group = Group.AnalysisIntegrity,
        Aspect = Aspect.Analysis,
        References =
        [
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.lint.allow"),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.lint.forbid"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.lint.override"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.lint.expect"
            ),
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.expect"),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.expect.intro"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.expect.fulfillment"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.expect.independent"
            ),
        ],
        Semantics =
            "forbid にした lint は、後の allow、expect、warn で下げられず、deny は受け入れても効かない",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                GuardForm,
                "既定で有効な全ての TypeModeling の診断が forbid に当たり、利用者が forbid を選ぶ書き方は無い。expect に当たる抑止も弱める書き方として禁じる。既定で無効の診断は、有効にした後に戻せる",
                "C# の .editorconfig、#pragma、SuppressMessage、NoWarn は区別なく診断を下げられ、下げることを禁じる仕組みが無い。型の約束の多くは診断が担うので、下げると約束が黙って消える"
            )
            {
                EnforcedBy = [Diagnostics.WeakenedDiagnostic],
            }
        ),
        Verifications = [Verification.Corpus, Verification.BuildIntegration],
    };

    /// <summary>診断の重大度を上げる設定</summary>
    public static readonly Capability SeverityConfiguration = new(
        "AnalysisIntegrity.SeverityConfiguration"
    )
    {
        Group = Group.AnalysisIntegrity,
        Aspect = Aspect.Analysis,
        References =
        [
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics"),
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.intro"),
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.lint"),
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.lint.intro"),
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.lint.level"),
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.lint.warn"),
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.lint.deny"),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.lint.reason"
            ),
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.lint.group"),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.lint.group.intro"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.lint.group.equivalence"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.lint.group.warnings"
            ),
        ],
        Semantics =
            "lint の重大度を、名前か群の名前で、範囲を決めて warn か deny に上げ、理由の文を添えられる",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                SeverityForm,
                "重大度は .editorconfig で file か directory の範囲に決め、型や member の範囲には決められない。群は category と TreatWarningsAsErrors に当たる。理由は .editorconfig の注釈に書き、診断の文には出ない",
                "C# の診断の重大度は属性で変えられず、設定の file と project の property だけが変える"
            )
            {
                EnforcedBy = [Diagnostics.WeakenedDiagnostic],
            }
        ),
        Verifications = [Verification.BuildIntegration],
    };

    private static Form GuardForm =>
        new(
            "GuardedDiagnostics",
            "dotnet_diagnostic.TYPMOD017.severity = none、#pragma warning disable TYPMOD017、[SuppressMessage(\"TypeModeling\", \"TYPMOD017\")] はどれも 022 の error",
            LanguageVersion.CSharp73
        );

    private static Form SeverityForm =>
        new(
            "EditorConfigSeverity",
            "dotnet_diagnostic.TYPMOD017.severity = error、dotnet_diagnostic.TYPMOD021.severity = warning、dotnet_analyzer_diagnostic.category-TypeModeling.severity = error",
            LanguageVersion.CSharp73
        );
}
