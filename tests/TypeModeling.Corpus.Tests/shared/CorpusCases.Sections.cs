using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>case の節の見出しの読み込み</summary>
internal static partial class CorpusCases
{
    /// <summary>節の開始と終了</summary>
    private sealed partial class CaseReader
    {
        private void Open(string[] words)
        {
            _text.Clear();
            (_inShared, _inLanguageShared, _section) = words switch
            {
                ["shared"] when _shared is null && _sections.Count == 0 => (true, false, null),
                ["shared", "language"]
                    when _shared is not null && _languageShared is null && _sections.Count == 0 => (
                    false,
                    true,
                    null
                ),
                ["form", var id] => (
                    false,
                    false,
                    new FormSection(id, SupportRange.LanguageVersions[0], "")
                ),
                ["form", var id, "from", var version] => (
                    false,
                    false,
                    new FormSection(id, ParseVersion(version), "")
                ),
                _ => throw new FormatException(
                    $"{resource}: 節の見出しは「//# shared」(一度だけ、最初)、それに続く「//# shared language」(一度だけ、省略できる)、「//# form <形の ID> [from <版>]」、形の節に続く「//# library」: {string.Join(' ', words)}"
                ),
            };
        }

        private void OpenLibrary()
        {
            if (_section is null || _sectionText is not null)
            {
                throw new FormatException(
                    $"{resource}: //# library の節は形の節の後に一度だけ置く"
                );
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
                        ? _section with
                        {
                            Text = _text.ToString(),
                        }
                        : _section with
                        {
                            Text = _sectionText,
                            Library = _text.ToString(),
                        }
                );
            }

            _inShared = false;
            _inLanguageShared = false;
            _section = null;
            _sectionText = null;
        }
    }
}
