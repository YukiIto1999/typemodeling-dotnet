using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>union の照合の能力</summary>
public static partial class UnionCapabilities
{
    /// <summary>union の値の照合</summary>
    public static readonly Capability Matching = new("Union.Matching")
    {
        Group = Group.Union,
        Aspect = Aspect.Matching,
        References =
        [
            Unions("union-matching"),
            Unions("parenthesized-pattern"),
            Unions("var-pattern"),
            Unions("type-pattern"),
            Unions("declaration-pattern"),
            Unions("property-pattern"),
            Unions("positional-pattern"),
            Unions("constant-pattern"),
            Unions("when-constant_expression-is-not-null"),
            Unions("discard-pattern"),
            Unions("relational-pattern"),
            Unions("list-pattern"),
            Unions("logical-pattern"),
            Unions("union-exhaustiveness"),
            Unions("resolved-the-is-type-operator"),
            Unions("resolved-list-pattern"),
            Unions(
                "resolved-confirm-that-a-type-parameter-is-never-a-union-type-even-when-constrained-to-one"
            ),
            Unions("should-direct-value-property-matching-follow-union-rules"),
            FSharpPattern("constant-patterns"),
            FSharpPattern("type-test-pattern"),
            FSharpPattern("patterns-that-have-type-annotations"),
            FSharpPattern("contrasting-type-annotations-and-type-test-patterns"),
            new(FSharpSources.DiscriminatedUnions, "is-properties-on-cases"),
            new(RustSources.Patterns, "r-patterns.path"),
            new(RustSources.Patterns, "r-patterns.path.syntax"),
            new(RustSources.Patterns, "r-patterns.path.intro"),
            new(RustSources.Patterns, "r-patterns.path.unqualified"),
            new(RustSources.Patterns, "r-patterns.path.qualified"),
            new(RustSources.Patterns, "r-patterns.path.refutable"),
        ],
        Semantics =
            "union の値への pattern は、型を確かめる pattern(型、宣言、型付きの property と positional、定数、関係)を Value に当て、型を持たない pattern(var、_、型なしの property と positional、list)を union の値そのものに当てる。is の型の演算子は型の pattern と同じ意味で、全ての case 型を扱う照合は網羅である。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                Library(
                    ValueMatchingForm,
                    Diagnostics.UnionTypePatternBeforeCSharp15,
                    Diagnostics.UnionValuePatternBeforeCSharp15,
                    Diagnostics.ClosedSwitchNotExhaustive
                )
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(UnionMatchingForm)),
        ],
        Migrations =
        [
            new(ValueMatchingForm, UnionMatchingForm, CodeFixes.MigrateUnionMatching)
            {
                Exclusions =
                [
                    new(
                        "IncompatibleTypePattern",
                        "どの case 型とも互換でない型を確かめる pattern は、C# 15 の union への照合に書くと { Value: … } に包んでも error になる。Value への照合のままで後の形でも同じ意味なので、code fix は書き換えない。"
                    ),
                    new(
                        "TupleNotMatchedByPosition",
                        "Value を要素に持つ組を、位置で照合せずに束縛するか型か property で照合する pattern は、要素を union にすると束縛した組の型が変わる。Value への照合のままで後の形でも同じ意味なので、code fix は書き換えない。"
                    ),
                ],
            },
        ],
        CodeFixes = [CodeFixes.AddUnionValueAccess, CodeFixes.UseUnionValueExpression],
        Verifications = [Verification.Corpus],
    };

    /// <summary>入れ子の union の一つの pattern での照合</summary>
    public static readonly Capability NestedMatching = new("Union.NestedMatching")
    {
        Group = Group.Union,
        Aspect = Aspect.Matching,
        References =
        [
            Unions("union-matching"),
            Unions("property-pattern"),
            Unions("positional-pattern"),
            new(RustSources.Patterns, "r-patterns.tuple-struct"),
            new(
                FSharpSources.DiscriminatedUnions,
                "using-discriminated-unions-for-tree-data-structures"
            ),
        ],
        Semantics =
            "入れ子の union の値は一つの pattern で外側と内側の case を同時に照合し、網羅は入れ子の case の組で判定する。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                new Provision.ByAlternative(
                    LayeredForm,
                    "外側の case を束縛してから内側の Value を別の switch で照合し、網羅は層ごとに判定する。",
                    "C# 15 より前の pattern は union を unwrap せず、{ Value: … } の入れ子は Roslyn 5.12 の 15 より前の版で error になる。"
                )
                {
                    EnforcedBy =
                    [
                        Diagnostics.UnionValuePatternBeforeCSharp15,
                        Diagnostics.ClosedSwitchNotExhaustive,
                    ],
                }
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(NestedPatternForm)),
        ],
        Migrations =
        [
            new(LayeredForm, NestedPatternForm, CodeFixes.MigrateNestedUnionMatching)
            {
                Exclusions =
                [
                    new(
                        "FallThroughLaterSection",
                        "内側の switch 文に合わない値は外側の switch を抜け、外側の後の節には進まない。一つの入れ子の pattern にすると、その値が外側の後の節(default など)に合って意味が変わるので、外側の後の節がその値に合いうる層は書き換えない。"
                    ),
                ],
            },
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>union の照合の null の扱い</summary>
    public static readonly Capability Nullability = new("Union.Nullability")
    {
        Group = Group.Union,
        Aspect = Aspect.Nullability,
        References =
        [
            Unions("nullability"),
            Unions("when-constant_expression-is-null"),
            Unions("resolved-nullable-value-types-as-union-case-types"),
            Unions("resolved-default-nullable-state-of-value-property"),
            Unions("resolved-union-matching-for-nullable-of-a-union-value-type"),
            Unions(
                "resolved-should-post-condition-attributes-affect-default-nullability-of-a-union-instance"
            ),
            Unions("resolved-checking-instance-itself-for-null"),
            FSharpPattern("null-pattern"),
        ],
        Semantics =
            "Value の既定の null 状態は、どれかの case 型が null を取りうれば maybe null で、そのとき全ての case を扱っても null を扱わない照合は警告する。組の式の要素に置いて照合する Value も、その要素の null を扱わなければ警告する。null の pattern は Value が null かを確かめる。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                Library(ValueNullArmForm, Diagnostics.UnionNullUnhandled)
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(UnionNullArmForm)),
        ],
        Migrations = [new(ValueNullArmForm, UnionNullArmForm, CodeFixes.MigrateUnionMatching)],
        CodeFixes = [CodeFixes.AddNullArm],
        Verifications = [Verification.Corpus],
    };

    private static Form ValueMatchingForm =>
        new(
            "ValueMatching",
            "pet.Value switch { Cat c => …, Dog d => … }(7.3 は switch (pet.Value) の文。C# 15 でも網羅の判定を保つ)",
            CSharp73
        );

    private static Form UnionMatchingForm =>
        new("UnionMatching", "pet switch { Cat c => …, Dog d => … }", CSharp15);

    private static Form LayeredForm =>
        new(
            "LayeredMatching",
            "result.Value switch { Ok<Pet> ok => ok.Value.Value switch { Cat c => …, Dog d => … }, Error e => … }(7.3 は switch 文の入れ子、C# 15 の union への照合に書き換えた層は .Value の無い層も)",
            CSharp73
        );

    private static Form NestedPatternForm =>
        new(
            "NestedUnionPattern",
            "result switch { Ok<Pet>(Cat c) => …, Ok<Pet>(Dog d) => …, Error e => … }",
            CSharp15
        );

    private static Form ValueNullArmForm =>
        new(
            "ValueNullArm",
            "pet.Value switch { Cat c => …, Dog d => …, null => … }(7.3 は case null:)",
            CSharp73
        );

    private static Form UnionNullArmForm =>
        new("UnionNullArm", "pet switch { Cat c => …, Dog d => …, null => … }", CSharp15);
}
