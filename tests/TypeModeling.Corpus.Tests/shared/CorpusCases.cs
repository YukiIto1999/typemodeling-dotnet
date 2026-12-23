using System.Text;
using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>埋め込みの corpus の case の読み込み</summary>
internal static class CorpusCases
{
    private const string Prefix = "cases/";
    private const string Extension = ".cs";
    private const string Directive = "//@ ";
    private const string SectionMarker = "//# ";

    /// <summary>この assembly に埋め込んだ全ての case</summary>
    public static IReadOnlyList<CorpusCase> All { get; } = Load();

    /// <summary>case の本文の読み込み</summary>
    /// <param name="resource">resource の名前「cases/{群}/{能力の field}/{名前}.cs」</param>
    /// <param name="text">case の本文</param>
    /// <returns>case</returns>
    /// <exception cref="FormatException">置き場か書式の誤り</exception>
    public static CorpusCase Parse(string resource, string text)
    {
        var parts = resource.Replace('\\', '/')[Prefix.Length..^Extension.Length].Split('/');
        if (parts.Length != 3)
        {
            throw new FormatException($"{resource}: case の置き場は cases/<群>/<能力の field>/<名前>.cs");
        }

        var reader = new CaseReader(resource);
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            reader.Read(line);
        }

        return reader.Finish($"{parts[0]}.{parts[1]}", parts[2]);
    }

    private static CorpusCase[] Load()
    {
        var assembly = typeof(CorpusCases).Assembly;
        return
        [
            .. assembly
                .GetManifestResourceNames()
                .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal)
                .Select(name =>
                {
                    using var stream = assembly.GetManifestResourceStream(name)!;
                    using var text = new StreamReader(stream);
                    return Parse(name, text.ReadToEnd());
                }),
        ];
    }

    /// <summary>case の本文を行ごとに読む状態</summary>
    /// <param name="resource">誤りの報告に使う resource の名前</param>
    private sealed class CaseReader(string resource)
    {
        private readonly List<Expectation> _expectations = [];
        private readonly List<string> _enabled = [];
        private readonly List<Difference> _differences = [];
        private readonly List<FormSection> _sections = [];
        private readonly StringBuilder _text = new();
        private string? _shared;
        private string? _languageShared;
        private string? _sectionText;
        private string? _prints;
        private string? _exclusion;
        private LanguageVersion _requires = SupportRange.LanguageVersions[0];
        private FormSection? _section;
        private bool _inShared;
        private bool _inLanguageShared;

        public void Read(string line)
        {
            if (line.StartsWith(SectionMarker, StringComparison.Ordinal) && line[SectionMarker.Length..].Trim() == "library")
            {
                OpenLibrary();
            }
            else if (line.StartsWith(SectionMarker, StringComparison.Ordinal))
            {
                Close();
                Open(line[SectionMarker.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
            else if (line.StartsWith(Directive, StringComparison.Ordinal) && _section is null && !_inShared && !_inLanguageShared)
            {
                ReadHeader(line[Directive.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries));
                return;
            }
            else if (line.StartsWith(Directive, StringComparison.Ordinal))
            {
                ReadSectionDirective(line[Directive.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
            else if (_section is null && !_inShared && !_inLanguageShared && line.Trim().Length > 0 && !line.TrimStart().StartsWith("//", StringComparison.Ordinal))
            {
                throw new FormatException($"{resource}: 最初の節より前には //@ の行と comment だけを書く: {line}");
            }

            _text.Append(line).Append('\n');
        }

        public CorpusCase Finish(string capabilityId, string name)
        {
            Close();
            return new(capabilityId, name)
            {
                Expectations = _expectations,
                Prints = _prints,
                Enabled = _enabled,
                Exclusion = _exclusion,
                Requires = _requires,
                Shared = _shared ?? throw new FormatException($"{resource}: //# shared の節が無い"),
                LanguageShared = _languageShared,
                Differences = _differences,
                Sections = _sections,
            };
        }

        private void Open(string[] words)
        {
            _text.Clear();
            (_inShared, _inLanguageShared, _section) = words switch
            {
                ["shared"] when _shared is null && _sections.Count == 0 => (true, false, null),
                ["shared", "language"] when _shared is not null && _languageShared is null && _sections.Count == 0 => (false, true, null),
                ["form", var id] => (false, false, new FormSection(id, SupportRange.LanguageVersions[0], "")),
                ["form", var id, "from", var version] => (false, false, new FormSection(id, ParseVersion(version), "")),
                _ => throw new FormatException(
                    $"{resource}: 節の見出しは「//# shared」(一度だけ、最初)、それに続く「//# shared language」(一度だけ、省略できる)、「//# form <形の ID> [from <版>]」、形の節に続く「//# library」: {string.Join(' ', words)}"
                ),
            };
        }

        private void OpenLibrary()
        {
            if (_section is null || _sectionText is not null)
            {
                throw new FormatException($"{resource}: //# library の節は形の節の後に一度だけ置く");
            }

            _sectionText = _text.ToString();
            _text.Clear();
        }

        private void Close()
        {
            if (_inShared)
            {
                _shared = _text.ToString();
            }
            else if (_inLanguageShared)
            {
                _languageShared = _text.ToString();
            }
            else if (_section is not null)
            {
                _sections.Add(
                    _sectionText is null
                        ? _section with { Text = _text.ToString() }
                        : _section with { Text = _sectionText, Library = _text.ToString() }
                );
            }

            _inShared = false;
            _inLanguageShared = false;
            _section = null;
            _sectionText = null;
        }

        private void ReadHeader(string[] words)
        {
            switch (words)
            {
                case ["enable", var id]:
                    _enabled.Add(id);
                    break;
                case ["requires", var version]:
                    _requires = ParseVersion(version);
                    break;
                case ["prints", ..]:
                    _prints = string.Join(' ', words[1..]);
                    break;
                case ["no-migration", var exclusion, ..]:
                    _exclusion = exclusion;
                    break;
                case ["differs", "expect", var id, ['#', .. var label], _, ..]:
                    _differences.Add(new($"{id} #{label}", string.Join(' ', words[4..])));
                    break;
                case ["differs", CorpusPairs.PrintsItem, _, ..]:
                    _differences.Add(new(CorpusPairs.PrintsItem, string.Join(' ', words[2..])));
                    break;
                default:
                    _expectations.Add(ParseExpectation(words));
                    break;
            }
        }

        private void ReadSectionDirective(string[] words)
        {
            if (_section is null)
            {
                throw new FormatException($"{resource}: shared の節に //@ は書けない");
            }

            _section = words switch
            {
                ["prints", ..] => _section with { Prints = string.Join(' ', words[1..]) },
                _ => _section with { Expectations = [.. _section.Expectations, ParseExpectation(words)] },
            };
        }

        private Expectation ParseExpectation(string[] words) =>
            words switch
            {
                ["expect", var id, ['#', .. var label]] => new(id, label, NullableOnly: false),
                ["expect", var id, ['#', .. var label], "nullable"] => new(id, label, NullableOnly: true),
                _ => throw new FormatException(
                    $"{resource}: 指示は expect <ID> #<label> [nullable]、prints <text>、enable <ID>、requires <版>、no-migration <除外の ID> [説明]、differs expect <ID> #<label> <理由>、differs prints <理由>: {string.Join(' ', words)}"
                ),
            };

        private LanguageVersion ParseVersion(string version) =>
            Enum.TryParse<LanguageVersion>(version, out var parsed) && SupportRange.LanguageVersions.Contains(parsed)
                ? parsed
                : throw new FormatException($"{resource}: 版は {string.Join('、', SupportRange.LanguageVersions)} のどれか: {version}");
    }
}
