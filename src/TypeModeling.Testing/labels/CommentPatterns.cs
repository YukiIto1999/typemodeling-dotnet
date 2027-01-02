using System.Text.RegularExpressions;

namespace TypeModeling.Testing.Labels;

/// <summary>file の書式ごとの引用とコメントの正規表現</summary>
/// <remarks>
/// コメントの本文を取る group は line と block と xml
/// 引用の照合はコメントの記号に見える引用の中の文字を飛ばす用途
/// 閉じない引用の読み違いは同じ行の中だけ
/// </remarks>
internal static partial class CommentPatterns
{
    /// <summary>名前か拡張子で決まる書式の正規表現</summary>
    /// <param name="path">file の path</param>
    /// <returns>引用とコメントの正規表現かコメントの書式を決められない file での null</returns>
    internal static Regex? Of(string path) =>
        Path.GetFileName(path) is "Containerfile" or "Dockerfile"
            ? HashLine()
            : Path.GetExtension(path) switch
            {
                ".cs" => CSharp(),
                ".ts"
                or ".tsx"
                or ".mts"
                or ".cts"
                or ".js"
                or ".jsx"
                or ".mjs"
                or ".cjs"
                or ".jsonc"
                or ".tsp"
                or ".java"
                or ".gradle" => Script(),
                ".css" => Css(),
                ".sql" => Sql(),
                ".py" => Python(),
                ".sh"
                or ".ps1"
                or ".nix"
                or ".yml"
                or ".yaml"
                or ".toml"
                or ".jq"
                or ".fga"
                or ".conf"
                or ".env"
                or ".envrc"
                or ".npmrc"
                or ".editorconfig"
                or ".globalconfig"
                or ".service"
                or ".timer" => Hash(),
                ".gitignore"
                or ".gitattributes"
                or ".dockerignore"
                or ".csharpierignore"
                or ".feature"
                or ".tsv" => HashLine(),
                ".txt" => SlashLine(),
                ".html" => Html(),
                ".xml"
                or ".csproj"
                or ".props"
                or ".targets"
                or ".slnx"
                or ".axaml"
                or ".xaml"
                or ".resx"
                or ".config"
                or ".svg" => Xml(),
                _ => null,
            };

    /// <summary>C# の引用と実装コメントと XML のドキュメントコメント</summary>
    [GeneratedRegex(
        """"
        (?<raw>"{3,})[\s\S]*?(?<!")\k<raw>(?!")
        | @\$?"(?:[^"]|"")*"
        | "(?:[^"\\\n]|\\.)*"
        | '(?:[^'\\\n]|\\.)+'
        | (?:^[ \t]*///(?!/)(?<xml>.*)(?:\n|\z))+
        | //+(?<line>.*)
        | /\*(?<block>[\s\S]*?)\*/
        """",
        RegexOptions.Multiline | RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace
    )]
    private static partial Regex CSharp();

    /// <summary>TypeScript と同じ記号の言語の引用と正規表現の literal とコメント</summary>
    /// <remarks>演算子か開き括弧の後の / だけを正規表現の literal の始まりとする近似</remarks>
    [GeneratedRegex(
        """
        `(?:[^`\\]|\\[\s\S])*`
        | "(?:[^"\\\n]|\\.)*"
        | '(?:[^'\\\n]|\\.)*'
        | (?<=(?:[(\[,=:!&|?]|=>|\breturn)\s*)/(?![*/])(?:[^/\\\[\n]|\\.|\[(?:[^\]\\\n]|\\.)*\])+/
        | (?<!:)//+(?<line>.*)
        | /\*(?<block>[\s\S]*?)\*/
        """,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace
    )]
    private static partial Regex Script();

    /// <summary>CSS の引用とコメント</summary>
    [GeneratedRegex(
        """
        "(?:[^"\\\n]|\\.)*"
        | '(?:[^'\\\n]|\\.)*'
        | /\*(?<block>[\s\S]*?)\*/
        """,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace
    )]
    private static partial Regex Css();

    /// <summary>SQL の引用とコメント</summary>
    [GeneratedRegex(
        """
        '(?:[^'\n]|'')*'
        | "[^"\n]*"
        | --(?<line>.*)
        | /\*(?<block>[\s\S]*?)\*/
        """,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace
    )]
    private static partial Regex Sql();

    /// <summary>Python の引用とコメントと文として置いた docstring</summary>
    /// <remarks>開き括弧か演算子の次の行頭の三重引用符は値の文字列</remarks>
    [GeneratedRegex(
        """"
        (?<=^[ \t]*)(?<![(\[{,=+%]\s*)[rR]?"""(?<block>[\s\S]*?)"""
        | """[\s\S]*?"""
        | '''[\s\S]*?'''
        | "(?:[^"\\\n]|\\.)*"
        | '(?:[^'\\\n]|\\.)*'
        | (?<!\S)\#(?<line>.*)
        """",
        RegexOptions.Multiline | RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace
    )]
    private static partial Regex Python();

    /// <summary>行の途中から # のコメントを置ける書式の引用とコメント</summary>
    /// <remarks>行頭か空白の後の記号だけをコメントの始まりとする判定</remarks>
    [GeneratedRegex(
        """
        "(?:[^"\\\n]|\\.)*"
        | '[^'\n]*'
        | (?<!\S)\#(?<line>.*)
        | (?<!\S)/\*(?<block>[\s\S]*?)\*/
        | <\#(?<block>[\s\S]*?)\#>
        """,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace
    )]
    private static partial Regex Hash();

    /// <summary>行頭の # のコメント</summary>
    [GeneratedRegex(@"^[ \t]*#(?<line>.*)", RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    private static partial Regex HashLine();

    /// <summary>行頭の // のコメント</summary>
    [GeneratedRegex("^[ \t]*//(?<line>.*)", RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    private static partial Regex SlashLine();

    /// <summary>XML のコメント</summary>
    [GeneratedRegex(@"<!--(?<block>[\s\S]*?)-->", RegexOptions.ExplicitCapture)]
    private static partial Regex Xml();

    /// <summary>HTML と中の script と style の引用とコメント</summary>
    [GeneratedRegex(
        """
        <!--(?<block>[\s\S]*?)-->
        | "[^"\n]*"
        | '[^'\n]*'
        | (?<!:)//+(?<line>.*)
        | /\*(?<block>[\s\S]*?)\*/
        """,
        RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace
    )]
    private static partial Regex Html();
}
