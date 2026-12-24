using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>網羅と到達の判定に入る pattern の能力</summary>
public static partial class ExhaustivenessCapabilities
{
    /// <summary>when の guard を持つ arm</summary>
    public static readonly Capability Guard = new("Exhaustiveness.Guard")
    {
        Group = Group.Exhaustiveness,
        Aspect = Aspect.Matching,
        References =
        [
            RustMatch("r-expr.match.guard"),
            RustMatch("r-expr.match.guard.intro"),
            RustMatch("r-expr.match.guard.condition"),
            RustMatch("r-expr.match.guard.behavior"),
            RustMatch("r-expr.match.guard.next"),
            RustMatch("r-expr.match.guard.bound-variables"),
            RustMatch("r-expr.match.guard.value"),
            RustMatch("r-expr.match.guard.let"),
            RustMatch("r-expr.match.guard.chains"),
            RustMatch("r-expr.match.guard.chains.intro"),
            RustMatch("r-expr.match.guard.chains.order"),
            RustMatch("r-expr.match.guard.chains.bindings"),
            RustMatch("r-expr.match.guard.chains.or"),
            FSharpMatch("guards-on-patterns"),
        ],
        Semantics =
            "guard を持つ arm は pattern に合い guard が真の値だけを扱い、偽なら次の arm へ進む。guard を持つ arm は網羅に数えない。",
        Bands = Spans.Everywhere(
            Library(
                GuardedArm,
                Diagnostics.ExhaustiveStatementMissesCase,
                Diagnostics.ClosedSwitchGuardedRemainder
            )
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>or pattern と選択肢ごとの束縛</summary>
    public static readonly Capability OrPattern = new("Exhaustiveness.OrPattern")
    {
        Group = Group.Exhaustiveness,
        Aspect = Aspect.Matching,
        References =
        [
            RustMatch("r-expr.match.or-pattern"),
            RustMatch("r-expr.match.or-patterns-restriction"),
            RustMatch("r-expr.match.binding-restriction"),
            RustPattern("r-patterns.or"),
            RustPattern("r-patterns.constraints"),
            RustPattern("r-patterns.constraints.pattern"),
            RustPattern("r-patterns.constraints.match-type-check"),
            RustPattern("r-patterns.constraints.exhaustiveness-or-pattern"),
            RustPattern("r-patterns.behavior"),
            RustPattern("r-patterns.behavior.nested-or-patterns"),
            RustPattern("r-patterns.precedence"),
            FSharpPattern("or-pattern"),
            FSharpPattern("and-pattern"),
            Unions("logical-pattern"),
        ],
        Semantics =
            "or pattern は選択肢のどれかに合う値に合い、網羅では選択肢の和を扱う。全ての選択肢は同じ名前と型の変数を束縛し、合った選択肢の値がその変数に入る。",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                Alternatives,
                "選択肢の中で変数を束縛できない。束縛が要るときは選択肢ごとに arm を分け、共通の処理を method に出す。",
                "C# は or pattern の中の変数の宣言を CS8780 で禁じ、並べた case のラベルが宣言した変数は確定しない(CS0165)。"
            )
            {
                EnforcedBy =
                [
                    Diagnostics.ExhaustiveStatementMissesCase,
                    Diagnostics.ClosedSwitchNotExhaustive,
                ],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>case の値の成分の分解</summary>
    public static readonly Capability Deconstruction = new("Exhaustiveness.Deconstruction")
    {
        Group = Group.Exhaustiveness,
        Aspect = Aspect.Matching,
        References =
        [
            RustPattern("r-patterns.destructure"),
            RustPattern("r-patterns.destructure.intro"),
            RustPattern("r-patterns.destructure.wildcard"),
            RustPattern("r-patterns.destructure.named-field-shorthand"),
            RustPattern("r-patterns.struct"),
            RustPattern("r-patterns.struct.syntax"),
            RustPattern("r-patterns.struct.intro"),
            RustPattern("r-patterns.struct.constraint-struct"),
            RustPattern("r-patterns.struct.constraint-union"),
            RustPattern("r-patterns.struct.namespace"),
            RustPattern("r-patterns.struct.ignore-rest"),
            RustPattern("r-patterns.struct.binding-shorthand"),
            RustPattern("r-patterns.struct.refutable"),
            RustPattern("r-patterns.tuple-struct"),
            RustPattern("r-patterns.tuple-struct.syntax"),
            RustPattern("r-patterns.tuple-struct.intro"),
            RustPattern("r-patterns.tuple-struct.namespace"),
            RustPattern("r-patterns.tuple-struct.refutable"),
            RustPattern("r-patterns.tuple"),
            RustPattern("r-patterns.tuple.syntax"),
            RustPattern("r-patterns.tuple.intro"),
            RustPattern("r-patterns.tuple.rest-syntax"),
            RustPattern("r-patterns.tuple.refutable"),
            RustPattern("r-patterns.wildcard"),
            RustPattern("r-patterns.wildcard.syntax"),
            RustPattern("r-patterns.wildcard.intro"),
            RustPattern("r-patterns.wildcard.struct-matcher"),
            RustPattern("r-patterns.wildcard.no-binding"),
            RustPattern("r-patterns.wildcard.refutable"),
            RustPattern("r-patterns.rest"),
            RustPattern("r-patterns.rest.syntax"),
            RustPattern("r-patterns.rest.intro"),
            RustPattern("r-patterns.rest.refutable"),
            RustPattern("r-patterns.rest.allowed-patterns"),
            FSharpPattern("identifier-patterns"),
            FSharpPattern("variable-patterns"),
            FSharpPattern("as-pattern"),
            FSharpPattern("tuple-pattern"),
            FSharpPattern("record-pattern"),
            FSharpPattern("wildcard-pattern"),
            new(FSharpSources.DiscriminatedUnions, "unwrapping-discriminated-unions"),
            new(FSharpSources.Records, "pattern-matching-with-records"),
        ],
        Semantics =
            "case の値の成分を位置か名前で pattern に当て、成分ごとに変数を束縛するか照合する。成分の pattern も網羅と到達の判定に入る。",
        Bands =
        [
            .. Spans.LanguageLacks(
                CSharp73,
                CSharp8,
                Positional,
                "C# 7.3 に位置と property の pattern が無い。代わりに型の pattern で束縛して成分の property を読む。"
            ),
            Spans.Between(
                CSharp8,
                CSharp15,
                Library(
                    Positional,
                    Diagnostics.ClosedSwitchNotExhaustive,
                    Diagnostics.UnreachableArm
                )
            ),
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>反駁できる pattern による条件つきの束縛</summary>
    public static readonly Capability RefutableBinding = new("Exhaustiveness.RefutableBinding")
    {
        Group = Group.Exhaustiveness,
        Aspect = Aspect.Matching,
        References =
        [
            RustPattern("r-patterns"),
            RustPattern("r-patterns.syntax"),
            RustPattern("r-patterns.intro"),
            RustPattern("r-patterns.use"),
            RustPattern("r-patterns.let"),
            RustPattern("r-patterns.param"),
            RustPattern("r-patterns.if-let"),
            RustPattern("r-patterns.while-let"),
            RustPattern("r-patterns.for"),
            RustPattern("r-patterns.refutable"),
            new(RustSources.Statements, "r-statement.let"),
            new(RustSources.Statements, "r-statement.let.syntax"),
            new(RustSources.Statements, "r-statement.let.intro"),
            new(RustSources.Statements, "r-statement.let.constraint"),
            new(RustSources.Statements, "r-statement.let.behavior"),
            FSharpPattern("pattern-matching"),
            FSharpPattern("remarks"),
        ],
        Semantics =
            "反駁できる pattern は合わない値の分岐を持つ構文(if let、let-else、while let)でだけ値を束縛し、束縛した変数は合った分岐でだけ確定する。反駁できない束縛(let、引数、for)は全ての値に合う pattern に限る。",
        Bands = Spans.Everywhere(new Provision.ByLanguage(ConditionalBinding)),
        Verifications = [Verification.Corpus],
    };

    private static Form GuardedArm =>
        new(
            "GuardedArm",
            "case Circle c when c.Radius > 0:(8 から switch 式の Circle c when c.Radius > 0 =>)",
            CSharp73
        );

    private static Form Alternatives =>
        new(
            "StackedAlternatives",
            "case Circle _: case Square _:(9 から Circle or Square)",
            CSharp73
        );

    private static Form Positional =>
        new(
            "PositionalSubpatterns",
            "shape switch { Circle(var radius) => …, Rectangle { Width: 0 } => …, Rectangle r => … }",
            CSharp8
        );

    private static Form ConditionalBinding =>
        new(
            "ConditionalBinding",
            "if (!(shape is Circle c)) return; Use(c.Radius);(9 から is not Circle c)",
            CSharp73
        );
}
