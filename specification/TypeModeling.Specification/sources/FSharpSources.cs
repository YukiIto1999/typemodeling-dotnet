namespace TypeModeling.Specification;

/// <summary>F# の意味の出所
/// 公開中の言語の参照と最新の安定版の FSharp.Core の signature</summary>
public static class FSharpSources
{
    /// <summary>判別共用体</summary>
    public static readonly Source DiscriminatedUnions = Reference(
        "fsharp-discriminated-unions",
        "F# の判別共用体",
        "discriminated-unions.md"
    );

    /// <summary>パターン</summary>
    public static readonly Source PatternMatching = Reference(
        "fsharp-pattern-matching",
        "F# のパターン",
        "pattern-matching.md"
    );

    /// <summary>match 式</summary>
    public static readonly Source MatchExpressions = Reference(
        "fsharp-match-expressions",
        "F# の match 式",
        "match-expressions.md"
    );

    /// <summary>アクティブパターン</summary>
    public static readonly Source ActivePatterns = Reference(
        "fsharp-active-patterns",
        "F# のアクティブパターン",
        "active-patterns.md"
    );

    /// <summary>option</summary>
    public static readonly Source Options = Reference(
        "fsharp-options",
        "F# の option",
        "options.md"
    );

    /// <summary>値の option</summary>
    public static readonly Source ValueOptions = Reference(
        "fsharp-value-options",
        "F# の値の option",
        "value-options.md"
    );

    /// <summary>Result</summary>
    public static readonly Source Results = Reference(
        "fsharp-results",
        "F# の Result",
        "results.md"
    );

    /// <summary>レコード</summary>
    public static readonly Source Records = Reference(
        "fsharp-records",
        "F# のレコード",
        "records.md"
    );

    /// <summary>単位</summary>
    public static readonly Source UnitsOfMeasure = Reference(
        "fsharp-units-of-measure",
        "F# の単位",
        "units-of-measure.md"
    );

    /// <summary>網羅しない照合の警告</summary>
    public static readonly Source IncompleteMatches = Reference(
        "fsharp-fs0025",
        "F# の FS0025(網羅しない照合)",
        "compiler-messages/fs0025.md"
    );

    /// <summary>Option と ValueOption の module</summary>
    public static readonly Source OptionModule = Core(
        "fsharp-core-option",
        "FSharp.Core の Option と ValueOption の module",
        "option.fsi"
    );

    /// <summary>Result の module</summary>
    public static readonly Source ResultModule = Core(
        "fsharp-core-result",
        "FSharp.Core の Result の module",
        "result.fsi"
    );

    private static Source Reference(string id, string title, string path) =>
        new(
            id,
            title,
            new Origin.GitHubFile(
                "dotnet/docs",
                "main",
                $"docs/fsharp/language-reference/{path}",
                Outline.MarkdownHeadings
            )
        );

    private static Source Core(string id, string title, string path) =>
        new(
            id,
            title,
            new Origin.NuGetPackage(
                "FSharp.Core",
                $"src/fsharp/src/FSharp.Core/{path}",
                Outline.FSharpSignature
            )
        );
}
