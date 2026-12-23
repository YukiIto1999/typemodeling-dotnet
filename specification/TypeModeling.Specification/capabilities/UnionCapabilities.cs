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
            new(FSharpSources.DiscriminatedUnions, "using-discriminated-unions-for-tree-data-structures"),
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
            "union の宣言は case 型の列を持つ struct で、case 型ごとの公開のコンストラクタ、object? の Value、IUnion の実装を持ち、本体に member を足せる。case 型は object に変換できる任意の型で、重なり、入れ子、null を許す。",
        Bands = [Spans.Between(CSharp73, CSharp14, Library(CaseForm)), Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(UnionForm))],
        Migrations = [new(CaseForm, UnionForm, CodeFixes.MigrateUnionDeclaration)],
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
        References = [Unions("union-declarations"), Unions("resolved-union-declaration-members"), Unions("lowering")],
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

    private static Form CaseForm =>
        new(
            "CaseDeclaration",
            "[Union] public partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }(生成は lowering と同じ member と case ごとの implicit 演算子。C# 15 でも同じ意味を保つ)",
            CSharp73
        );

    private static Form UnionForm => new("UnionDeclaration", "public union Pet(Cat, Dog);", CSharp15);

    private static Form ConstructorForm => new("PartialConstructorDeclaration", "[Union] public partial struct Pet { public partial Pet(Cat value); public partial Pet(Dog value); }", CSharp14);

    private static Provision.ByLibrary Library(Form form, params DiagnosticSpec[] enforcedBy) => new(form) { EnforcedBy = enforcedBy };

    private static SectionRef Unions(string anchor) => new(CSharpSources.Unions, anchor);

    private static SectionRef RustEnum(string anchor) => new(RustSources.Enumerations, anchor);

    private static SectionRef FSharpPattern(string anchor) => new(FSharpSources.PatternMatching, anchor);
}
