using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>union の値の構築と変換の能力</summary>
public static partial class UnionCapabilities
{
    /// <summary>case の値から union への暗黙の変換</summary>
    public static readonly Capability Conversion = new("Union.Conversion")
    {
        Group = Group.Union,
        Aspect = Aspect.ConstructionAndConversion,
        References =
        [
            Unions("union-behaviors"),
            Unions("union-conversions"),
            Unions("union-conversions-1"),
            Unions("resolved-where-do-they-belong-among-other-conversions-priority-wise"),
            Unions("resolved-nullable-conversions"),
            Unions("resolved-lifted-conversions"),
            Unions("resolved-block-union-conversion-from-an-instance-of-a-base-type"),
        ],
        Semantics =
            "case 型への標準の暗黙の変換を持つ値は union と struct の union の Nullable へ暗黙に変換され、その case の作成の member を呼ぶ。利用者定義の暗黙の変換が優先し、union 変換は他の変換と連鎖せず、明示の union 変換は無い。",
        Bands =
        [
            Spans.Between(CSharp73, CSharp14, Library(ImplicitForm)),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(ImplicitForm)),
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>interface 型の case の値からの union 変換</summary>
    public static readonly Capability InterfaceCaseConversion = new("Union.InterfaceCaseConversion")
    {
        Group = Group.Union,
        Aspect = Aspect.ConstructionAndConversion,
        References =
        [
            Unions("resolved-block-union-conversion-from-an-instance-of-an-interface-type"),
            Unions("union-conversions"),
        ],
        Semantics = "interface 型の case の値からも union 変換で union を作る。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                new Provision.ByAlternative(
                    ExplicitCaseConstruction,
                    "interface 型の値から暗黙に変換できず、case のコンストラクタを呼んで作る。",
                    "C# は interface からの利用者定義の変換を CS0552 で禁じるので、生成の implicit 演算子で与えられない。"
                )
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(InterfaceImplicitForm)),
        ],
        Migrations =
        [
            new(
                ExplicitCaseConstruction,
                InterfaceImplicitForm,
                CodeFixes.MigrateUnionInterfaceConversion
            ),
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>case を持たない union の値の禁止</summary>
    public static readonly Capability DefaultState = new("Union.DefaultState")
    {
        Group = Group.Union,
        Aspect = Aspect.ConstructionAndConversion,
        References =
        [
            RustEnum("r-items.enum.intro"),
            new(FSharpSources.DiscriminatedUnions, "struct-discriminated-unions"),
            Unions("well-formedness"),
            Unions("obsolete-clarify-rules-around-default-values-of-struct-union-types"),
        ],
        Semantics =
            "union の値はどれかの case を持つ。default が case を持たない struct の union は、その default を作る式を診断で拒む。"
            + "default が case を持つ union(Option の None)の default はその case である。",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                CaseValueOnly,
                "default 式と引数なしの構築は 015 が禁じるが、配列の要素と初期化子の無い field の default は検出できない。"
                    + "その値の Value は null で、null の pattern に一致し、null の arm の無い switch 式は SwitchExpressionException を投げ、switch 文はどの case も実行しない。"
                    + "Result はその値の HasValue 以外の観測で InvalidOperationException を投げる",
                "C# の struct は全ての型に case を持たない default の値があり、言語はそれを禁じられない"
            )
            {
                EnforcedBy = [Diagnostics.UninitializedUnion],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    private static Form ImplicitForm =>
        new(
            "ImplicitConversion",
            "Pet pet = cat;([Union] の宣言には case ごとの implicit 演算子を生成し、custom union は利用者が演算子を書く)",
            CSharp73
        );

    private static Form ExplicitCaseConstruction =>
        new(
            "InterfaceCaseConstructor",
            "Pet pet = new Pet(animal);(animal は interface 型の case の値)",
            CSharp73
        );

    private static Form InterfaceImplicitForm =>
        new("InterfaceCaseImplicitConversion", "Pet pet = animal;", CSharp15);

    private static Form CaseValueOnly =>
        new(
            "CaseValueOnly",
            "Pet pet = new Pet(cat);(default(Pet) と new Pet() は、default が case を持たない union の struct では TYPMOD015 の error)",
            CSharp73
        );
}
