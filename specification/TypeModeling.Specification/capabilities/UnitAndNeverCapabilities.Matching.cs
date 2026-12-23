namespace TypeModeling.Specification;

/// <summary>Never を持つ case を省く照合の能力</summary>
public static partial class UnitAndNeverCapabilities
{
    /// <summary>switch 式で値を持たない case の arm を省くこと</summary>
    public static readonly Capability UninhabitedArmsInExpressions = new(
        "UnitAndNever.UninhabitedArmsInExpressions"
    )
    {
        Group = Group.UnitAndNever,
        Aspect = Aspect.ExhaustivenessAndReachability,
        References = [new SectionRef(RustSources.MatchExpressions, "r-expr.match.empty")],
        Semantics = "値を持たない型を含む case は起こりえないので、それを挙げない照合も網羅になる",
        Bands =
        [
            .. Spans.LanguageLacks(
                LanguageVersion.CSharp73,
                LanguageVersion.CSharp8,
                ValueSwitchForm,
                "switch 式が無い"
            ),
            Spans.Between(
                LanguageVersion.CSharp8,
                LanguageVersion.CSharp14,
                new Provision.ByLibrary(ValueSwitchForm)
                {
                    EnforcedBy = [Diagnostics.ClosedSwitchNotExhaustive],
                }
            ),
            Spans.Between(
                LanguageVersion.CSharp15,
                LanguageVersion.CSharp15,
                new Provision.ByLibrary(UnionSwitchForm)
                {
                    EnforcedBy = [Diagnostics.ClosedSwitchNotExhaustive],
                }
            ),
        ],
        Migrations =
        [
            new Migration(ValueSwitchForm, UnionSwitchForm, CodeFixes.MigrateUnionMatching)
            {
                Exclusions =
                [
                    new(
                        "ClosedClassSubject",
                        "照合の対象が union でなく閉じた class なら、照合は Value を通さず、前の形のまま後の形と同じ意味になる。書き換える Value への照合が無いので、code fix は書き換えない。"
                    ),
                ],
            },
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>網羅の意図の switch 文で値を持たない case の節を省くこと</summary>
    public static readonly Capability UninhabitedArmsInStatements = new(
        "UnitAndNever.UninhabitedArmsInStatements"
    )
    {
        Group = Group.UnitAndNever,
        Aspect = Aspect.ExhaustivenessAndReachability,
        References = [new SectionRef(RustSources.MatchExpressions, "r-expr.match.empty")],
        Semantics =
            "値を持たない型を含む case は起こりえないので、それを挙げない照合の文も網羅になる",
        Bands =
        [
            Spans.Between(
                LanguageVersion.CSharp73,
                LanguageVersion.CSharp14,
                new Provision.ByLibrary(ValueStatementForm)
                {
                    EnforcedBy = [Diagnostics.ExhaustiveStatementMissesCase],
                }
            ),
            Spans.Between(
                LanguageVersion.CSharp15,
                LanguageVersion.CSharp15,
                new Provision.ByLibrary(UnionStatementForm)
                {
                    EnforcedBy = [Diagnostics.ExhaustiveStatementMissesCase],
                }
            ),
        ],
        Migrations =
        [
            new Migration(ValueStatementForm, UnionStatementForm, CodeFixes.MigrateUnionMatching),
        ],
        Verifications = [Verification.Corpus],
    };

    private static Form ValueSwitchForm =>
        new(
            "ValueSwitchWithoutNeverArm",
            "Result<int, Never> result; result.Value switch { Succeeded<int> s => s.Value }。TYPMOD101 が Failed<Never> の欠けによる CS8509 を抑止する",
            LanguageVersion.CSharp8
        );

    private static Form UnionSwitchForm =>
        new(
            "UnionSwitchWithoutNeverArm",
            "result switch { Succeeded<int> s => s.Value }",
            LanguageVersion.CSharp15
        );

    private static Form ValueStatementForm =>
        new(
            "ValueStatementWithoutNeverCase",
            "switch (result.Value) { case Succeeded<int> s: … break; default: throw new InvalidOperationException(); }。025 は Failed<Never> の節を求めない",
            LanguageVersion.CSharp73
        );

    private static Form UnionStatementForm =>
        new(
            "UnionStatementWithoutNeverCase",
            "switch (result) { case Succeeded<int> s: … break; default: throw new InvalidOperationException(); }",
            LanguageVersion.CSharp15
        );
}
