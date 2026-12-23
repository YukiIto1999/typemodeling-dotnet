namespace TypeModeling.Specification;

/// <summary>C# の意味の出所
/// C# 15 の仕様と C# 16 で予定される提案</summary>
/// <remarks>
/// 正本: csharplang の main の提案
/// C# 15 に入っていない union の提案(case 型の属性・case 型を通る型推論・
/// discriminated-unions の下の構想)の言語に入った版での追加
/// </remarks>
public static class CSharpSources
{
    /// <summary>C# 15 の union</summary>
    public static readonly Source Unions = Proposal(
        "csharp-unions",
        "C# 15 の union の仕様",
        "proposals/csharp-15.0/unions.md"
    );

    /// <summary>C# 15 の閉じた class の階層</summary>
    public static readonly Source ClosedHierarchies = Proposal(
        "csharp-closed-hierarchies",
        "C# 15 の閉じた class の階層の仕様",
        "proposals/csharp-15.0/closed-hierarchies.md"
    );

    /// <summary>閉じた enum(C# 16 の予定)</summary>
    public static readonly Source ClosedEnums = Proposal(
        "csharp-closed-enums",
        "閉じた enum の提案",
        "proposals/closed-enums.md"
    );

    private static Source Proposal(string id, string title, string path) =>
        new(
            id,
            title,
            new Origin.GitHubFile("dotnet/csharplang", "main", path, Outline.MarkdownHeadings)
        );
}
