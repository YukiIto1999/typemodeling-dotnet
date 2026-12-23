namespace TypeModeling.Specification;

/// <summary>捨ててはならない値の能力</summary>
public static partial class MustUseCapabilities
{
    /// <summary>捨ててはならない型と method を示す属性</summary>
    public static readonly Capability Attribute = new("MustUse.Attribute")
    {
        Group = Group.MustUse,
        Aspect = Aspect.Declaration,
        References =
        [
            new SectionRef(RustSources.DiagnosticAttributes, "r-attributes.diagnostics.must_use"),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.intro"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.syntax"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.allowed-positions"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.duplicates"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.message"
            ),
        ],
        Semantics = "型か関数に、その値を使うべきことと、任意の理由の文を一度だけ付ける",
        Bands = Spans.Everywhere(new Provision.ByLibrary(AttributeForm)),
        Verifications = [Verification.Corpus],
    };

    /// <summary>捨てた値の報告</summary>
    public static readonly Capability DiscardedValue = new("MustUse.DiscardedValue")
    {
        Group = Group.MustUse,
        Aspect = Aspect.Analysis,
        References =
        [
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.type"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.type-uninhabited"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.fn"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.trait"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.trait-function"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.trait-impl-function"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.wrapping-suppression"
            ),
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.block-expr"
            ),
            new SectionRef(RustSources.Statements, "r-statement.expr"),
            new SectionRef(RustSources.Statements, "r-statement.expr.intro"),
        ],
        Semantics =
            "式文の式が使うべき型の値か、使うべき関数の呼び出しなら警告し、理由の文を示す。失敗の型が値を持たない Result<Unit, E> は除く",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                DiscardForm,
                "interface の実装の method に付けた属性も、その method の直接の呼び出しに効く。C# に block 式は無く(RustAttributeAndStatementExclusions.Statements)、Rust の lint が見通す block の末尾の式に当たるものが無い。await した呼び出しは await の後の型で判定する",
                "C# の実装の method は interface を経ずに直接呼べるので、実装に付けた属性を無視すると直接の呼び出しが漏れる"
            )
            {
                EnforcedBy = [Diagnostics.MustUseDiscarded],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>明示して捨てる書き方</summary>
    public static readonly Capability ExplicitDiscard = new("MustUse.ExplicitDiscard")
    {
        Group = Group.MustUse,
        Aspect = Aspect.Analysis,
        References =
        [
            new SectionRef(
                RustSources.DiagnosticAttributes,
                "r-attributes.diagnostics.must_use.underscore-idiom"
            ),
        ],
        Semantics = "使うべき値を _ への代入で受けると、捨てる意図を示したことになり報告しない",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(ExplicitDiscardForm)
            {
                EnforcedBy = [Diagnostics.MustUseDiscarded],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    private static Form AttributeForm =>
        new(
            "MustUse",
            "[MustUse(\"失敗を捨てると検証が抜ける\")] public Result<Order, PlaceError> Place(…)。理由を省いた [MustUse] も書ける。class、struct、interface、method に一度だけ付く",
            LanguageVersion.CSharp73
        );

    private static Form DiscardForm =>
        new(
            "DiscardedValue",
            "order.Place(cart); は 017 の警告で、理由の文を診断の文に含める",
            LanguageVersion.CSharp73
        );

    private static Form ExplicitDiscardForm =>
        new("Discard", "_ = order.Place(cart);", LanguageVersion.CSharp73);
}
