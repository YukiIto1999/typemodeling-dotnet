using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

/// <summary>Rust のパターンの束縛と参照で、どの能力にも写さない節</summary>
public static partial class RustPatternExclusions
{
    /// <summary>識別子の pattern による束縛</summary>
    public static readonly IReadOnlyList<Exclusion> Identifiers =
    [
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# の var pattern と宣言 pattern が合った値を変数に束縛し、var pattern は全ての値に合う(7.0)。C# の局所変数は常に代入でき、mut に当たる書き方は無い。",
            "r-patterns.ident",
            "r-patterns.ident.syntax",
            "r-patterns.ident.intro",
            "r-patterns.ident.bare"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# は property pattern と位置 pattern の後に名前を書いて合った値を束縛し(8)、他の pattern には and var で名前を添える(>= 1 and <= 5 and var e、9)。8 より前は宣言 pattern と when の guard で書く。",
            "r-patterns.ident.scrutinized"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# は一つの pattern で同じ名前を二度宣言すると error にする(CS0128、7.0)。",
            "r-patterns.ident.unique"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# の var pattern は null を含む全ての値に合い(7.0)、名前を添えた pattern は元の pattern と同じ値に合う(8 の property pattern、9 の and pattern)。",
            "r-patterns.ident.refutable"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            GivenByCSharp,
            "C# の pattern に書いた名前は定数か型として解決し(7.0、型だけの pattern は 9)、束縛は var か型の後の名前で書くので、名前だけの pattern が変数を束縛することは無い。",
            "r-patterns.ident.precedent"
        ),
        .. Excluding.Sections(
            RustSources.Patterns,
            NotTypeModeling,
            "変数の scope と shadowing は型のモデル化でない。C# は pattern の変数で同じ scope か外側の局所変数と同じ名前を宣言すると error にする(CS0128、CS0136。C# の規則に従う)。",
            "r-patterns.ident.scope"
        ),
    ];

    /// <summary>束縛の move、copy、参照と binding mode</summary>
    public static readonly IReadOnlyList<Exclusion> BindingModes =
    [
        .. Excluding.Sections(
            RustSources.Patterns,
            NotTypeModeling,
            "束縛の move、copy、参照と binding mode は所有と参照の規則で、型のモデル化でない。C# の pattern の束縛は値型の値を写し、参照型の参照を写す(C# の規則に従う)。move の後の値を使えないことに頼る affine な typestate も書けない。代わりに状態を型引数か状態ごとの型で区別し(Connection<Closed> の Open() が Connection<Opened> を返す。Closed と Opened は値を作らない phantom の型)、遷移の method だけが次の状態の値を返すようにする。この代替は遷移の前の値の参照を残すので、古い状態の値を再び使えてしまい、TypeModeling はそれを検出しない。",
            "r-patterns.ident.move",
            "r-patterns.ident.ref",
            "r-patterns.ident.ref-ignored",
            "r-patterns.ident.constraint",
            "r-patterns.ident.binding",
            "r-patterns.ident.binding.intro",
            "r-patterns.ident.binding.non-reference",
            "r-patterns.ident.binding.default-mode",
            "r-patterns.ident.binding.move",
            "r-patterns.ident.binding.top-down",
            "r-patterns.ident.binding.auto-deref",
            "r-patterns.ident.binding.ref",
            "r-patterns.ident.binding.ref-mut",
            "r-patterns.ident.binding.nested-references",
            "r-patterns.ident.binding.mode-limitations-binding",
            "r-patterns.ident.binding.mode-limitations-reference",
            "r-patterns.ident.binding.mixed"
        ),
    ];

    /// <summary>参照の pattern</summary>
    public static readonly IReadOnlyList<Exclusion> ReferencePatterns =
    [
        .. Excluding.Sections(
            RustSources.Patterns,
            NotTypeModeling,
            "参照を外して借用する pattern は参照と借用の規則で、型のモデル化でない。C# の pattern は参照を外す段を持たず、参照型の値に直接当てる(C# の規則に従う)。",
            "r-patterns.ref",
            "r-patterns.ref.syntax",
            "r-patterns.ref.intro",
            "r-patterns.ref.ref-ref",
            "r-patterns.ref.mut",
            "r-patterns.ref.refutable"
        ),
    ];

    /// <summary>edition ごとの差</summary>
    public static readonly IReadOnlyList<Exclusion> Editions =
    [
        .. Excluding.Sections(
            RustSources.Patterns,
            NotTypeModeling,
            "Rust の edition ごとの表記と binding mode の規則の差は型のモデル化でない。C# の pattern は LangVersion の規則に従う。",
            "r-patterns.range.edition2021",
            "r-patterns.ident.binding.mode-limitations-binding-edition2024",
            "r-patterns.ident.binding.mode-limitations-reference-edition2024"
        ),
    ];
}
