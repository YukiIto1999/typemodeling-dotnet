using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

/// <summary>Rust の診断の属性と文の文書で、どの能力にも写さない節</summary>
public static class RustAttributeAndStatementExclusions
{
    /// <summary>item を非推奨にする属性</summary>
    public static readonly IReadOnlyList<Exclusion> Deprecated =
    [
        .. Excluding.Sections(
            RustSources.DiagnosticAttributes,
            GivenByCSharp,
            "C# 1.0 の [Obsolete] が型、member、enum の member を非推奨にし、使う所で警告する。説明は message の引数に書く。",
            "r-attributes.diagnostics.deprecated",
            "r-attributes.diagnostics.deprecated.intro",
            "r-attributes.diagnostics.deprecated.syntax",
            "r-attributes.diagnostics.deprecated.allowed-positions"
        ),
    ];

    /// <summary>trait の診断の文言を調える属性</summary>
    public static readonly IReadOnlyList<Exclusion> DiagnosticNamespace =
    [
        .. Excluding.Sections(
            RustSources.DiagnosticAttributes,
            NotTypeModeling,
            "compiler の error の文言を調える属性の置き場。C# は属性で compiler の診断の文言を変えない。",
            "r-attributes.diagnostic.namespace",
            "r-attributes.diagnostic.namespace.intro",
            "r-attributes.diagnostic.namespace.unknown-invalid-syntax"
        ),
        .. Excluding.Sections(
            RustSources.DiagnosticAttributes,
            NotTypeModeling,
            "trait を実装しない型への error の文言を調える属性。C# は interface の制約の違反を compiler の文言のまま報告する。",
            "r-attributes.diagnostic.on_unimplemented",
            "r-attributes.diagnostic.on_unimplemented.intro",
            "r-attributes.diagnostic.on_unimplemented.allowed-positions",
            "r-attributes.diagnostic.on_unimplemented.syntax",
            "r-attributes.diagnostic.on_unimplemented.keys",
            "r-attributes.diagnostic.on_unimplemented.note-repetition",
            "r-attributes.diagnostic.on_unimplemented.repetition",
            "r-attributes.diagnostic.on_unimplemented.unknown-keys",
            "r-attributes.diagnostic.on_unimplemented.format-string",
            "r-attributes.diagnostic.on_unimplemented.format-parameters",
            "r-attributes.diagnostic.on_unimplemented.invalid-formats",
            "r-attributes.diagnostic.on_unimplemented.invalid-string"
        ),
        .. Excluding.Sections(
            RustSources.DiagnosticAttributes,
            NotTypeModeling,
            "trait の実装を診断の候補から外す属性。C# は compiler の診断の候補を属性で変えない。",
            "r-attributes.diagnostic.do_not_recommend",
            "r-attributes.diagnostic.do_not_recommend.intro",
            "r-attributes.diagnostic.do_not_recommend.allowed-positions",
            "r-attributes.diagnostic.do_not_recommend.syntax"
        ),
    ];

    /// <summary>文の構文と分類</summary>
    public static readonly IReadOnlyList<Exclusion> Statements =
    [
        .. Excluding.Sections(
            RustSources.Statements,
            NotTypeModeling,
            "文の構文と分類で、型のモデル化でない。C# の文の規則に従う。",
            "r-statement",
            "r-statement.syntax",
            "r-statement.intro",
            "r-statement.kind",
            "r-statement.decl"
        ),
        .. Excluding.Sections(
            RustSources.Statements,
            NotTypeModeling,
            "式文の構文で、型のモデル化でない。C# の if と switch 文は値を持たず、式文の規則は C# に従う。C# に複数の文の後の末尾の式を値にする block 式は無い。代わりに、値を一つの式で書けるなら switch 式か条件演算子を、文が要るなら局所の関数か method に出して return で値を返す。どちらも block の中の変数を外へ見せない点は同じだが、局所の関数の中の return は囲む関数を抜けず、break と continue も囲む loop に届かない。",
            "r-statement.expr.syntax",
            "r-statement.expr.restriction-semicolon",
            "r-statement.expr.constraint-block"
        ),
        .. Excluding.Sections(
            RustSources.Statements,
            NotTypeModeling,
            "文の条件の compile と lint の属性で、型のモデル化でない。C# は #if と #pragma warning で書く。",
            "r-statement.attribute"
        ),
    ];

    /// <summary>局所の item の宣言</summary>
    public static readonly IReadOnlyList<Exclusion> LocalItems =
    [
        .. Excluding.Sections(
            RustSources.Statements,
            NotTypeModeling,
            "block の中の item の名前の scope の規則で、型のモデル化でない。C# は局所の関数を 7.0 から持ち、局所の型を持たないので、型は private の入れ子の型で書く。",
            "r-statement.item",
            "r-statement.item.intro",
            "r-statement.item.scope",
            "r-statement.item.associated-scope"
        ),
        .. Excluding.Sections(
            RustSources.Statements,
            NotTypeModeling,
            "局所の item が外の変数を capture しない規則で、型のモデル化でない。C# の局所の関数は capture し、C# 8 の static の局所の関数は capture しない。C# の規則に従う。",
            "r-statement.item.outer-generics"
        ),
    ];

    /// <summary>let の型の推論と変数の scope</summary>
    public static readonly IReadOnlyList<Exclusion> LetBindings =
    [
        .. Excluding.Sections(
            RustSources.Statements,
            GivenByCSharp,
            "C# 3.0 の var が初期化子から局所の変数の型を推論し、推論できなければ error にする。",
            "r-statement.let.inference"
        ),
        .. Excluding.Sections(
            RustSources.Statements,
            NotTypeModeling,
            "変数の scope と shadowing で、型のモデル化でない。C# は同じ名前の局所の変数の再宣言を禁じ、C# の scope の規則に従う。",
            "r-statement.let.scope"
        ),
    ];
}
