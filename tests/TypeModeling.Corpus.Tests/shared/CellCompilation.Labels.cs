using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Corpus.Tests;

/// <summary>source の行の label と診断の開始行の label</summary>
internal static partial class CellCompilation
{
    private static string?[] Labels(string source) =>
        [
            .. source
                .ReplaceLineEndings("\n")
                .Split('\n')
                .Select(line =>
                    LabelPattern().Match(line) is { Success: true } match
                        ? match.Groups["label"].Value
                        : null
                ),
        ];

    private static string Label(
        Diagnostic diagnostic,
        IReadOnlyDictionary<string, string?[]> labels
    )
    {
        var location = diagnostic.Location;
        if (!location.IsInSource)
        {
            return "";
        }

        if (
            location.SourceTree is not { FilePath: var path } tree
            || !labels.TryGetValue(path, out var lines)
        )
        {
            return $"generated:{Path.GetFileName(location.SourceTree?.FilePath)}";
        }

        var line = location.GetLineSpan().StartLinePosition.Line;
        var place = path == LibraryPath ? "library:" : "";
        return lines[line] ?? $"{place}L{line + 1}: {tree.GetText().Lines[line].ToString().Trim()}";
    }

    [GeneratedRegex(@"//\s*#(?<label>[\w.-]+)\s*$")]
    private static partial Regex LabelPattern();
}
