using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Labels;

namespace TypeModeling.Testing.Tests.Labels;

/// <summary>file の書式ごとのコメントの行の取り出しの検証</summary>
public sealed class CommentReaderTests
{
    /// <summary>C# の要素と文字列の literal を除いたコメントの行</summary>
    /// <returns>取り出しの検証の完了</returns>
    [Test]
    public async Task CSharp_comments_are_read_without_elements_and_strings() =>
        await Assert
            .That(
                Read(
                    "Copy.cs",
                    """"
                    /// <summary>値の写し</summary>
                    /// <param name="source">
                    /// 元の <see cref="Value"/> の値
                    /// </param>
                    /// <returns><c>null</c> でない値</returns>
                    /// <remarks>一つ目<br/>二つ目<para>三つ目</para></remarks>
                    /// <example><code>
                    /// Copy(); // 例の中の行。
                    /// </code></example>
                    static string Copy(string source)
                    {
                        // 実装の注記
                        var text = "// 文字列の中" + @"c:\" + '"' + $"{source}"; // 行末の注記
                        return """
                            // 生の文字列の中
                            """ + text; /* 一行目
                             * 二行目 */
                    }
                    """"
                )
            )
            .IsEqualTo(
                """
                1:値の写し
                3:元の X の値
                5:X でない値
                6:一つ目X二つ目
                6:三つ目
                12:実装の注記
                13:行末の注記
                16:一行目
                17:二行目
                """
            );

    /// <summary>TypeScript の JSDoc の tag とコードの例と文字列の literal を除いたコメントの行</summary>
    /// <returns>取り出しの検証の完了</returns>
    [Test]
    public async Task TypeScript_comments_are_read_without_tags_examples_and_strings() =>
        await Assert
            .That(
                Read(
                    "copy.tsx",
                    """
                    /**
                     * 値の写し
                     * ```ts
                     * copy(1); // 例の中の行。
                     * ```
                     * @param source - 元の {@link Value} の値
                     * @returns {number} 写した値
                     * @example
                     * copy(1); // 例の中の行。
                     */
                    const url = "https://example.com // 文字列の中";
                    const pattern = /\/\/ 正規表現の中/u; // 行末の注記
                    const text = `// template の中`;
                    const view = <div>{/* 描画の注記 */}</div>;
                    """
                )
            )
            .IsEqualTo(
                """
                2:値の写し
                6:元の X の値
                7:写した値
                12:行末の注記
                14:描画の注記
                """
            );

    /// <summary>記号の違う書式ごとのコメントの行と引用の中の記号の区別</summary>
    /// <param name="path">書式を決める file の名前</param>
    /// <param name="text">file の本文</param>
    /// <param name="lines">行の番号と本文</param>
    /// <returns>取り出しの検証の完了</returns>
    [Test]
    [Arguments("a.css", "a { content: \"/* 引用 */\"; } /* 注記 */", "1:注記")]
    [Arguments("a.sql", "select '-- 引用'; -- 注記\n/* 二行目 */", "1:注記\n2:二行目")]
    [Arguments(
        "a.py",
        "def f():\n    \"\"\"説明\"\"\"\n    x = \"\"\"# 値\"\"\"  # 注記",
        "2:説明\n3:注記"
    )]
    [Arguments("a.sh", "echo \"# 引用\" ${#x} # 注記", "1:注記")]
    [Arguments("a.ps1", "<# 一行目\n二行目 #>\n$x = 1 # 三行目", "1:一行目\n2:二行目\n3:三行目")]
    [Arguments("a.nix", "{ a = \"/* 引用 */\"; /* 注記 */ }", "1:注記")]
    [Arguments("a.yaml", "a: 'b # 引用' # 注記", "1:注記")]
    [Arguments(".gitignore", "# 注記\na # 名前", "1:注記")]
    [Arguments("Containerfile", "# 注記\nRUN a # 引数", "1:注記")]
    [Arguments("BannedSymbols.txt", "// 注記\nM:A;値 // 理由", "1:注記")]
    [Arguments("a.csproj", "<a>\n  <!-- 一行目\n       二行目 -->\n</a>", "2:一行目\n3:二行目")]
    [Arguments(
        "a.html",
        "<!-- 注記 -->\n<a href=\"https://example.com\">文</a>\n<script>// 二つ目</script>",
        "1:注記\n3:二つ目</script>"
    )]
    public async Task Comments_of_each_format_are_told_from_quoted_marks(
        string path,
        string text,
        string lines
    ) => await Assert.That(Read(path, text)).IsEqualTo(lines);

    /// <summary>コメントの書式を決められない file の対象からの除外</summary>
    /// <param name="path">file の名前</param>
    /// <returns>書式の判定の検証の完了</returns>
    [Test]
    [Arguments("README.md")]
    [Arguments("package.json")]
    [Arguments("icon.png")]
    public async Task A_file_without_a_known_comment_mark_has_no_pattern(string path) =>
        await Assert.That(CommentPatterns.Of(path)).IsNull();

    /// <summary>file の名前で決まる書式のコメントの行</summary>
    /// <param name="path">書式を決める file の名前</param>
    /// <param name="text">file の本文</param>
    /// <returns>行の番号と本文の行の並び</returns>
    private static string Read(string path, string text) =>
        string.Join(
            '\n',
            CommentReader
                .Read(text, CommentPatterns.Of(path)!)
                .Select(comment => $"{comment.Line}:{comment.Text}")
        );
}
