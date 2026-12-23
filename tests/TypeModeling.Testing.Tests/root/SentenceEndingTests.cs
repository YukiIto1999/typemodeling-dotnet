using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Tests.Closure;

namespace TypeModeling.Testing.Tests;

/// <summary>版管理するコメントと日本語の文書の文末の architecture-standard の sentence-endings への適合</summary>
/// <remarks>
/// 判定のうち文字で決まるものだけの検査
/// 体言止めの判定は動詞と形容詞の終止形の語尾の文字による近似
/// 対象は git が追跡する file
/// 失敗の出力への違反の位置の全件の列挙
/// </remarks>
public sealed partial class SentenceEndingTests
{
    /// <summary>
    /// 日本語のコメントの各行は句点と読点を使わず二つの関心を束ねない体言止めのラベル
    /// C# の読む範囲: 実装コメントとドキュメントコメントの本文
    /// 他の file の読む範囲: 書式のコメント
    /// 読点の代わりに空白で節をつないだ行も違反
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Japanese_comment_lines_are_noun_labels_without_punctuation()
    {
        var root = RepositoryRoot();
        var breaches = new List<string>();
        foreach (var path in await TrackedFiles(root))
        {
            var text = await File.ReadAllTextAsync(Path.Combine(root, path));
            breaches.AddRange(
                from comment in Comments(path, text)
                where JapaneseText().IsMatch(comment.Text)
                    && (LabelBreach().IsMatch(comment.Text)
                        || PredicateEnding().IsMatch(comment.Text)
                        || SpaceBetweenJapanese().IsMatch(comment.Text))
                select $"{path}:{comment.Line}: {comment.Text.Trim()}");
        }

        await Assert.That(string.Join('\n', breaches)).IsEmpty();
    }

    /// <summary>
    /// 日本語の文書の段落と箇条書きの各行は句点で終わる一つの文
    /// 見出し・表・code の fence・ラベルで始まる箇条・link の定義は対象の外
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Japanese_document_lines_hold_one_sentence_ending_with_a_full_stop()
    {
        var root = RepositoryRoot();
        var breaches = new List<string>();
        foreach (var path in (await TrackedFiles(root)).Where(path => path.EndsWith(".md", StringComparison.Ordinal)))
        {
            var lines = (await File.ReadAllTextAsync(Path.Combine(root, path))).ReplaceLineEndings("\n").Split('\n');
            if (!JapaneseDocument(lines))
                continue;

            breaches.AddRange(
                from line in SentenceLines(lines)
                where JapaneseText().IsMatch(line.Text)
                    && (!SentenceEnd().IsMatch(line.Text) || InnerFullStop().IsMatch(line.Text))
                select $"{path}:{line.Line}: {line.Text.Trim()}");
        }

        await Assert.That(string.Join('\n', breaches)).IsEmpty();
    }

    /// <summary>Markdown の段落と箇条書きの行</summary>
    /// <param name="lines">文書の行</param>
    /// <returns>文を置く行の inline の code を除いた本文</returns>
    private static IEnumerable<CommentLine> SentenceLines(string[] lines)
    {
        string? fence = null;
        for (var index = FrontMatterEnd(lines); index < lines.Length; index++)
        {
            var trimmed = lines[index].TrimStart();
            var inFence = fence is not null;
            fence = NextFence(fence, trimmed);
            if (!inFence && fence is null && trimmed.Length > 0 && !NonSentenceLine().IsMatch(trimmed))
                yield return new CommentLine(index + 1, InlineCode().Replace(trimmed, "c"));
        }
    }

    /// <summary>一行を読んだ後の code の fence</summary>
    /// <param name="fence">行の前で開いている fence の記号か開いていないときの null</param>
    /// <param name="trimmed">先頭の空白を除いた行</param>
    /// <returns>行の後で開いている fence の記号か開いていないときの null</returns>
    private static string? NextFence(string? fence, string trimmed)
    {
        string? marker = trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal)
            ? trimmed[..3]
            : null;
        if (fence is null)
            return marker;

        return marker == fence ? null : fence;
    }

    /// <summary>日本語で書いた文書かの判定</summary>
    /// <param name="lines">文書の行</param>
    /// <returns>仮名を含む行が漢字も仮名も含まない英字の行より多ければ true</returns>
    private static bool JapaneseDocument(string[] lines) =>
        lines.Count(line => Kana().IsMatch(line))
        > lines.Count(line => AsciiLetter().IsMatch(line) && !JapaneseText().IsMatch(line));

    /// <summary>文書の先頭の YAML の front matter の次の行</summary>
    /// <param name="lines">文書の行</param>
    /// <returns>front matter の閉じの次の行の位置 front matter が無ければ 0</returns>
    private static int FrontMatterEnd(string[] lines)
    {
        if (lines.Length == 0 || lines[0] != "---")
            return 0;

        var close = Array.IndexOf(lines, "---", 1);
        return close < 0 ? 0 : close + 1;
    }

    /// <summary>test の source の path から辿ったリポジトリの根</summary>
    /// <param name="sourcePath">呼び出し元の test の source の絶対 path</param>
    /// <returns>TypeModeling.slnx を持つ directory の絶対 path</returns>
    private static string RepositoryRoot([CallerFilePath] string sourcePath = "")
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath) ?? "", "..", "..", ".."));
        return File.Exists(Path.Combine(root, "TypeModeling.slnx"))
            ? root
            : throw new InvalidOperationException($"{root} に TypeModeling.slnx が無い");
    }

    /// <summary>版管理する file</summary>
    /// <param name="root">リポジトリの根</param>
    /// <returns>根からの相対の path git の無い写し(mutation の原文の再生)では写しの全ての file</returns>
    private static async Task<IReadOnlyList<string>> TrackedFiles(string root)
    {
        if (!Directory.Exists(Path.Combine(root, ".git")) && !File.Exists(Path.Combine(root, ".git")))
        {
            return [.. Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
                .Where(path => !path.Split('/').Any(segment => segment is "bin" or "obj"))];
        }

        var start = new ProcessStartInfo(GitRepository.GitPath(), ["ls-files", "-z"])
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var git = Process.Start(start) ?? throw new InvalidOperationException("git を起動できない");
        var output = git.StandardOutput.ReadToEndAsync();
        var error = git.StandardError.ReadToEndAsync();
        await git.WaitForExitAsync();
        if (git.ExitCode != 0)
            throw new InvalidOperationException($"git ls-files が {git.ExitCode} で終了: {await error}");

        return [.. (await output).Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(path => File.Exists(Path.Combine(root, path)))];
    }

    /// <summary>平仮名・片仮名・漢字のどれかを含む文字列</summary>
    [GeneratedRegex(@"[\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}]")]
    private static partial Regex JapaneseText();

    /// <summary>ラベルに置けない句点・読点と二つの関心を束ねる語</summary>
    [GeneratedRegex("[。、，．]|および|または")]
    private static partial Regex LabelBreach();

    /// <summary>
    /// 動詞か形容詞の終止形か「です」「ます」の語尾で終わる行
    /// 一つ・二つ・ずつ・いくつの「つ」は名詞の語尾
    /// 行末の閉じ括弧・コロン・空白は語尾の後に続いてよい記号
    /// </summary>
    [GeneratedRegex(@"(?:[うくぐすぬぶむるただ]|(?<![一二三四五六七八九十幾くず])つ|ない|たい|しい|よい|いい)[)）」』\]:：\s]*$")]
    private static partial Regex PredicateEnding();

    /// <summary>読点の代わりの空白で日本語の節をつないだ文字列</summary>
    [GeneratedRegex(@"[\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}][ \t\u3000]+[\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}]")]
    private static partial Regex SpaceBetweenJapanese();

    /// <summary>平仮名か片仮名を含む文字列</summary>
    [GeneratedRegex(@"[\p{IsHiragana}\p{IsKatakana}]")]
    private static partial Regex Kana();

    /// <summary>英字を含む文字列</summary>
    [GeneratedRegex("[A-Za-z]")]
    private static partial Regex AsciiLetter();

    /// <summary>文を置かない Markdown の行(見出し・表・HTML・link の定義・ラベルで始まる箇条・link だけの箇条)</summary>
    [GeneratedRegex(@"^(?:#|\||<|\[[^\]]+\]:|.*\s\|\s|[-*+]\s+[^:：。、]{1,24}[:：]\s|[-*+]\s+\[[^\]]+\]\([^)]+\)$)")]
    private static partial Regex NonSentenceLine();

    /// <summary>inline の code</summary>
    [GeneratedRegex("`[^`]+`")]
    private static partial Regex InlineCode();

    /// <summary>句点とその後に続いてよい閉じ括弧と強調の記号で終わる行</summary>
    [GeneratedRegex(@"。[)）」』*_]*$")]
    private static partial Regex SentenceEnd();

    /// <summary>後に別の文が続く行の途中の句点</summary>
    [GeneratedRegex(@"。[)）」』*_]*\s*[^)）」』*_\s]")]
    private static partial Regex InnerFullStop();
}
