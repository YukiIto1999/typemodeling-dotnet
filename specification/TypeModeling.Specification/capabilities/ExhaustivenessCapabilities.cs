using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>網羅と到達の判定の核。閉じた class、union、閉じた enum に共通する能力</summary>
public static partial class ExhaustivenessCapabilities
{
    /// <summary>閉じた型の値の switch 式の網羅</summary>
    public static readonly Capability SwitchExpression = new("Exhaustiveness.SwitchExpression")
    {
        Group = Group.Exhaustiveness,
        Aspect = Aspect.ExhaustivenessAndReachability,
        References =
        [
            ClosedHierarchies("exhaustiveness-in-switches"),
            Unions("union-exhaustiveness"),
            RustMatch("r-expr.match"),
            RustMatch("r-expr.match.syntax"),
            RustMatch("r-expr.match.intro"),
            RustMatch("r-expr.match.scrutinee"),
            RustPattern("r-patterns.match"),
            FSharpMatch("match-expressions"),
            FSharpMatch("syntax"),
            FSharpMatch("remarks"),
            new(FSharpSources.IncompleteMatches, "fs0025-incomplete-pattern-match"),
        ],
        Semantics = "閉じた型の値の switch 式は、全ての case を扱えば網羅で警告を出さず、扱わない case があれば警告し、実行時はその値で例外を投げる。",
        Bands =
        [
            .. Spans.LanguageLacks(CSharp73, CSharp8, SwitchArms, "C# 7.3 に switch 式が無い。網羅は default 節が throw だけの switch 文で書く。"),
            Spans.Between(CSharp8, CSharp15, Library(SwitchArms, Diagnostics.ClosedSwitchNotExhaustive, Diagnostics.ClosedSwitchGuardedRemainder)),
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>default 節が throw だけの switch 文を網羅の意図として確かめる</summary>
    public static readonly Capability ThrowingDefaultStatement = new("Exhaustiveness.ThrowingDefaultStatement")
    {
        Group = Group.Exhaustiveness,
        Aspect = Aspect.ExhaustivenessAndReachability,
        References =
        [
            new(FSharpSources.IncompleteMatches, "fs0025-incomplete-pattern-match"),
            RustMatch("r-expr.match.intro"),
            ClosedHierarchies("exhaustiveness-in-switches"),
            ClosedEnums("exhaustiveness-in-switches"),
        ],
        Semantics = "閉じた型の値を判別する文は全ての case を扱い、扱わない case があればコンパイル時に知らせる。",
        Bands = Spans.Everywhere(Library(ThrowingDefault, Diagnostics.ExhaustiveStatementMissesCase)),
        CodeFixes = [CodeFixes.AddMissingCases],
        Verifications = [Verification.Corpus],
    };

    /// <summary>先の arm が扱った値だけを受ける arm の到達の判定</summary>
    public static readonly Capability Reachability = new("Exhaustiveness.Reachability")
    {
        Group = Group.Exhaustiveness,
        Aspect = Aspect.ExhaustivenessAndReachability,
        References =
        [
            ClosedHierarchies("exhaustiveness-in-switches"),
            ClosedHierarchies("exhaustiveness-of-type-parameters-constrained-to-closed-type"),
            ClosedEnums("exhaustiveness-in-switches"),
            Unions("nullability"),
        ],
        Semantics =
            "先の arm が全ての値を扱った後の arm は到達できず error になる。union の Value の null はどの case 型にも当たらないので、全ての case の後の null の arm は到達できる。",
        Bands = Spans.Everywhere(Library(UnreachableBaseArm, Diagnostics.UnreachableArm)),
        Verifications = [Verification.Corpus],
    };

    /// <summary>case を挙げず、後から足す case を受け取る arm の禁止</summary>
    public static readonly Capability CatchAllArm = new("Exhaustiveness.CatchAllArm")
    {
        Group = Group.Exhaustiveness,
        Aspect = Aspect.ExhaustivenessAndReachability,
        LibraryRationale =
            "参照の仕様は、case を挙げずに残りを受ける arm を許す。後から case を足しても照合の漏れが見えなくなるので、閉じた型と union の照合に限り、設定で有効にする規律として禁じる。",
        Semantics =
            "閉じた型と union の照合は全ての case を名前で挙げ、残りを受ける arm(_、var、基底型、default 節)を置かない。default 節が throw だけの switch 文は網羅の意図なので除く。ライブラリの形と言語の形の両方に同じく効く。",
        Bands = Spans.Everywhere(Library(CatchAll, Diagnostics.CatchAllArm)),
        Verifications = [Verification.Corpus],
    };

    private static Form SwitchArms =>
        new(
            "SwitchExpressionArms",
            "shape switch { Circle c => c.Radius, Square s => s.Side }(C# 15 でも、union の Value への switch と [Closed] の型には TypeModeling の抑止が効く)",
            CSharp8
        );

    private static Form ThrowingDefault =>
        new(
            "ThrowingDefaultSwitchStatement",
            "switch (shape) { case Circle c: …; break; case Square s: …; break; default: throw new InvalidOperationException(); }。default 節の無い switch 文は C# の意味で部分的な照合で、合わない値では何もせずに抜けるので、TypeModeling も網羅を求めない。網羅を求めるには、8 からは switch 式を、文のままなら throw だけの default 節を書く",
            CSharp73
        );

    private static Form UnreachableBaseArm =>
        new("UnreachableArm", "switch (shape) { case Circle c: …; case Square s: …; case Shape other: … }(8 から switch 式の arm も同じ)", CSharp73);

    private static Form CatchAll =>
        new("CatchAllArm", "switch (shape) { case Circle c: …; default: …; }(8 から shape switch { Circle c => …, _ => … })", CSharp73);

    private static Provision.ByLibrary Library(Form form, params DiagnosticSpec[] enforcedBy) => new(form) { EnforcedBy = enforcedBy };

    private static SectionRef ClosedHierarchies(string anchor) => new(CSharpSources.ClosedHierarchies, anchor);

    private static SectionRef ClosedEnums(string anchor) => new(CSharpSources.ClosedEnums, anchor);

    private static SectionRef Unions(string anchor) => new(CSharpSources.Unions, anchor);

    private static SectionRef RustMatch(string anchor) => new(RustSources.MatchExpressions, anchor);

    private static SectionRef RustPattern(string anchor) => new(RustSources.Patterns, anchor);

    private static SectionRef FSharpMatch(string anchor) => new(FSharpSources.MatchExpressions, anchor);

    private static SectionRef FSharpPattern(string anchor) => new(FSharpSources.PatternMatching, anchor);
}
