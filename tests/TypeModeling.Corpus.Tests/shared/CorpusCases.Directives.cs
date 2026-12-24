using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>case の指示の行の読み込み</summary>
internal static partial class CorpusCases
{
    /// <summary>case と節の指示の解釈</summary>
    private sealed partial class CaseReader
    {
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
                _ => _section with
                {
                    Expectations = [.. _section.Expectations, ParseExpectation(words)],
                },
            };
        }

        private Expectation ParseExpectation(string[] words) =>
            words switch
            {
                ["expect", var id, ['#', .. var label]] => new(id, label, NullableOnly: false),
                ["expect", var id, ['#', .. var label], "nullable"] => new(
                    id,
                    label,
                    NullableOnly: true
                ),
                _ => throw new FormatException(
                    $"{resource}: 指示は expect <ID> #<label> [nullable]、prints <text>、enable <ID>、requires <版>、no-migration <除外の ID> [説明]、differs expect <ID> #<label> <理由>、differs prints <理由>: {string.Join(' ', words)}"
                ),
            };

        private LanguageVersion ParseVersion(string version) =>
            Enum.TryParse<LanguageVersion>(version, out var parsed)
            && SupportRange.LanguageVersions.Contains(parsed)
                ? parsed
                : throw new FormatException(
                    $"{resource}: 版は {string.Join('、', SupportRange.LanguageVersions)} のどれか: {version}"
                );
    }
}
