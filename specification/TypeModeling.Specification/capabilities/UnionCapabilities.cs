using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>union(C# 15)の宣言の能力</summary>
public static partial class UnionCapabilities
{
    /// <summary>union の宣言</summary>
    public static readonly Capability Declaration = new("Union.Declaration")
    {
        Group = Group.Union,
        Aspect = Aspect.Declaration,
        References =
        [
            Unions("detailed-design"),
            Unions("union-declarations"),
            Unions("syntax"),
            Unions("lowering"),
            Unions("resolved-is-union-declaration-a-record"),
            Unions("resolved-union-declaration-syntax"),
            new(FSharpSources.DiscriminatedUnions, "discriminated-unions"),
            new(FSharpSources.DiscriminatedUnions, "syntax"),
            new(FSharpSources.DiscriminatedUnions, "remarks"),
            new(FSharpSources.DiscriminatedUnions, "struct-discriminated-unions"),
            new(
                FSharpSources.DiscriminatedUnions,
                "using-discriminated-unions-for-tree-data-structures"
            ),
            new(FSharpSources.DiscriminatedUnions, "mutually-recursive-discriminated-unions"),
            new(FSharpSources.DiscriminatedUnions, "members"),
            RustEnum("r-items.enum"),
            RustEnum("r-items.enum.syntax"),
            RustEnum("r-items.enum.intro"),
            RustEnum("r-items.enum.decl"),
            RustEnum("r-items.enum.namespace"),
            RustEnum("r-items.enum.constructor"),
            RustEnum("r-items.enum.constructor-names"),
            RustEnum("r-items.enum.constructor-namespace"),
            RustEnum("r-items.enum.struct-expr"),
            RustEnum("r-items.enum.tuple-expr"),
            RustEnum("r-items.enum.path-expr"),
        ],
        Semantics =
            "union の宣言は case 型の列を持つ struct で、case 型ごとの公開のコンストラクタ、Value、IUnion の実装を持ち、本体に member を足せる。"
            + "Value の型は ValueTypes の決まりに従い、C# 8 からは null を取りうる case 型を持つときだけ object? で他は object、nullable の注釈の無い C# 7.3 では object で、C# 15 の Value の既定の null 状態と一致する。"
            + "case 型は object に変換できる任意の型で、重なり、入れ子、null を許す。",
        Bands =
        [
            Spans.Between(CSharp73, CSharp14, Library(CaseForm)),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(UnionForm)),
        ],
        Migrations = [ToUnionForm],
        RetiredForms =
        [
            new(
                new(ConstructorForm, CaseForm, CodeFixes.MigrateUnionPartialConstructorForm),
                Diagnostics.UnionPartialConstructorFormRetired,
                "0.6.0"
            ),
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>union の宣言の member の制約</summary>
    public static readonly Capability DeclarationConstraints = new("Union.DeclarationConstraints")
    {
        Group = Group.Union,
        Aspect = Aspect.DeclarationConstraint,
        References =
        [
            Unions("union-declarations"),
            Unions("resolved-union-declaration-members"),
            Unions("lowering"),
        ],
        Semantics =
            "union の宣言は instance の field、自動 property、field 風の event を持たず、引数一つの公開コンストラクタを明示せず、明示のコンストラクタは this(...) で生成のコンストラクタへ委ね、生成の member と衝突する member を宣言しない。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                Library(
                    CaseForm,
                    Diagnostics.UnionDeclarationNotStruct,
                    Diagnostics.UnionDeclarationInstanceState,
                    Diagnostics.UnionDeclarationPublicConstructor,
                    Diagnostics.UnionDeclarationConstructorWithoutThis,
                    Diagnostics.UnionDeclarationMemberProvider,
                    Diagnostics.UnionDeclarationInNonPartialType
                )
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(UnionForm)),
        ],
        Migrations =
        [
            new(CaseForm, UnionForm, CodeFixes.MigrateUnionDeclaration)
            {
                Exclusions =
                [
                    new(
                        "InvalidDeclaration",
                        "制約に反する宣言(instance の field、引数一つの公開コンストラクタ、this(...) に委ねないコンストラクタなど)は前の形で error(TYPMOD008、TYPMOD009、TYPMOD010)になり compile できないので、移行で保つ意味が無い。後の形に書き換えても同じ制約の error(CS9373、CS9374、CS9375)になるだけなので、code fix は error の宣言を書き換えない。"
                    ),
                ],
            },
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>宣言の帯と case 型が null を取りうるかごとの Value の型</summary>
    /// <remarks>
    /// C# 7.3 から C# 14 の帯: [Union] の宣言への生成の Value の型
    /// C# 15 の帯: 生成の Value と union の宣言の Value の既定の null 状態
    /// null を取りうる case 型: Nullable の値型・? か注釈の文脈の外の参照型・notnull の制約の無い型引数(struct と unmanaged の制約の型引数以外)
    /// </remarks>
    public static readonly IReadOnlyList<ValueTyping> ValueTypes =
    [
        new(CSharp73, CaseCanBeNull: false, "object"),
        new(CSharp73, CaseCanBeNull: true, "object"),
        new(CSharp8, CaseCanBeNull: false, "object"),
        new(CSharp8, CaseCanBeNull: true, "object?"),
    ];

    /// <summary>case 型が null を取りうるかごとの C# 15 より前の Value への switch 式の null の診断</summary>
    /// <remarks>全ての case 型の arm の後の null の arm: default の union の null の Value に当たる到達できる arm(TYPMOD006 の報告の外)</remarks>
    public static readonly IReadOnlyList<NullMatching> NullMatches =
    [
        new(CaseCanBeNull: false, WithoutNullArm: null, NullArmAfterCases: null),
        new(
            CaseCanBeNull: true,
            WithoutNullArm: Diagnostics.UnionNullUnhandled,
            NullArmAfterCases: null
        ),
    ];

    private static Form CaseForm =>
        new(
            "CaseDeclaration",
            "[Union] public partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }(生成は参照型の case だけなら lowering の member で Value の型は ValueTypes の決まり、値型の case を持つなら HasValue と TryGetValue を持つ custom union の member、と case ごとの implicit 演算子。C# 15 でも同じ意味を保つ)",
            CSharp73
        );

    private static Form UnionForm =>
        new("UnionDeclaration", "public union Pet(Cat, Dog);", CSharp15);

    private static Migration ToUnionForm =>
        new(CaseForm, UnionForm, CodeFixes.MigrateUnionDeclaration)
        {
            Exclusions =
            [
                new(
                    "ValueTypeCase",
                    "値型(Nullable<T> と class 制約の無い型引数を含む)の case を持つ型。生成の形は値型の case を boxing せずに持ち、union の宣言は Value の object 一つに boxing するので、C# 15 でも生成の形が最終形"
                ),
            ],
        };

    private static Form ConstructorForm =>
        new(
            "PartialConstructorDeclaration",
            "[Union] public partial struct Pet { public partial Pet(Cat value); public partial Pet(Dog value); }",
            CSharp14
        );

    private static Provision.ByLibrary Library(Form form, params DiagnosticSpec[] enforcedBy) =>
        new(form) { EnforcedBy = enforcedBy };

    private static SectionRef Unions(string anchor) => new(CSharpSources.Unions, anchor);

    private static SectionRef RustEnum(string anchor) => new(RustSources.Enumerations, anchor);

    private static SectionRef FSharpPattern(string anchor) =>
        new(FSharpSources.PatternMatching, anchor);

    /// <summary>Value の型の決まり</summary>
    /// <param name="From">決まりの効く最初の言語版
    /// 次に From が大きい決まりの言語版の前までの適用</param>
    /// <param name="CaseCanBeNull">null を取りうる case 型を持つか</param>
    /// <param name="Type">Value の型</param>
    public sealed record ValueTyping(LanguageVersion From, bool CaseCanBeNull, string Type);

    /// <summary>Value への switch 式の null の診断の決まり</summary>
    /// <param name="CaseCanBeNull">null を取りうる case 型を持つか</param>
    /// <param name="WithoutNullArm">全ての case 型を扱い null の arm を持たない switch 式への診断
    /// 診断なしのときの null</param>
    /// <param name="NullArmAfterCases">全ての case 型の arm の後の null の arm への診断
    /// 診断なしのときの null</param>
    public sealed record NullMatching(
        bool CaseCanBeNull,
        DiagnosticSpec? WithoutNullArm,
        DiagnosticSpec? NullArmAfterCases
    );
}
