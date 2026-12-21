using System.Text.RegularExpressions;

namespace TypeModeling.Specification;

/// <summary>F# の signature file(.fsi)の module の値を節として取り出す</summary>
/// <remarks>
/// 行頭の「module 名前 =」で module を切り替え、字下げした「val」の行を、その module の値として読む。
/// anchor は「module.値」で、表題は val の宣言。val より深く字下げした次の行からの続きは、一行に繋ぐ
/// </remarks>
public static partial class FSharpSignatureOutline
{
    /// <summary>signature file の節を取り出す</summary>
    /// <param name="text">signature file の本文</param>
    /// <returns>節。file の中の順</returns>
    public static IReadOnlyList<OutlineSection> Read(string text)
    {
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        var module = "";
        var sections = new List<OutlineSection>();
        foreach (var (line, index) in lines.Select((line, index) => (line, index)))
        {
            if (Module().Match(line) is { Success: true } declaration)
            {
                module = declaration.Groups["name"].Value;
            }
            else if (Value().Match(line) is { Success: true } value)
            {
                var name = value.Groups["name"].Value;
                sections.Add(new(module.Length == 0 ? name : $"{module}.{name}", Declaration(lines, index)));
            }
        }

        return sections;
    }

    /// <summary>val の行と、それより深く字下げした続きの行を一行に繋いだ宣言</summary>
    private static string Declaration(string[] lines, int index)
    {
        var depth = Depth(lines[index]);
        var continuation = lines.Skip(index + 1).TakeWhile(line => line.Trim().Length > 0 && Depth(line) > depth);
        return string.Join(" ", lines.Skip(index).Take(1).Concat(continuation).Select(line => line.Trim()));
    }

    private static int Depth(string line) => line.Length - line.TrimStart().Length;

    [GeneratedRegex(@"^module\s+(?<name>[\w.]+)\s*=")]
    private static partial Regex Module();

    [GeneratedRegex(@"^\s+val\s+(?:inline\s+)?(?:mutable\s+)?(?<name>``[^`]+``|\([^)]*\)|[A-Za-z_][\w']*)")]
    private static partial Regex Value();
}
