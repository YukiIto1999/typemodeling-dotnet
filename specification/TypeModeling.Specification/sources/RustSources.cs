namespace TypeModeling.Specification;

/// <summary>Rust の意味の出所
/// 最新の安定版の Rust reference と core の Option と Result</summary>
public static class RustSources
{
    /// <summary>列挙型</summary>
    public static readonly Source Enumerations = Reference(
        "rust-enumerations",
        "Rust の列挙型",
        "items/enumerations.md"
    );

    /// <summary>パターン</summary>
    public static readonly Source Patterns = Reference(
        "rust-patterns",
        "Rust のパターン",
        "patterns.md"
    );

    /// <summary>match 式</summary>
    public static readonly Source MatchExpressions = Reference(
        "rust-match-expr",
        "Rust の match 式",
        "expressions/match-expr.md"
    );

    /// <summary>never 型</summary>
    public static readonly Source NeverType = Reference(
        "rust-never-type",
        "Rust の never 型",
        "types/never.md"
    );

    /// <summary>診断の属性(must_use など)</summary>
    public static readonly Source DiagnosticAttributes = Reference(
        "rust-diagnostic-attributes",
        "Rust の診断の属性",
        "attributes/diagnostics.md"
    );

    /// <summary>型の体系の属性(non_exhaustive)</summary>
    public static readonly Source TypeSystemAttributes = Reference(
        "rust-type-system-attributes",
        "Rust の型の体系の属性",
        "attributes/type_system.md"
    );

    /// <summary>derive の属性</summary>
    public static readonly Source Derive = Reference(
        "rust-derive",
        "Rust の derive",
        "attributes/derive.md"
    );

    /// <summary>文(let-else を含む範囲)</summary>
    public static readonly Source Statements = Reference(
        "rust-statements",
        "Rust の文",
        "statements.md"
    );

    /// <summary>演算子の式(? を含む範囲)</summary>
    public static readonly Source OperatorExpressions = Reference(
        "rust-operator-expr",
        "Rust の演算子の式",
        "expressions/operator-expr.md"
    );

    /// <summary>core の Option</summary>
    public static readonly Source Option = new(
        "rust-std-option",
        "Rust の core の Option",
        new Origin.RustDoc("core/option/enum.Option.html")
    );

    /// <summary>core の Result</summary>
    public static readonly Source Result = new(
        "rust-std-result",
        "Rust の core の Result",
        new Origin.RustDoc("core/result/enum.Result.html")
    );

    private static Source Reference(string id, string title, string path) =>
        new(id, title, new Origin.RustReference($"src/{path}"));
}
