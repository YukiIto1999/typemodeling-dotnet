using TypeModeling.Specification;

namespace TypeModeling.Specification.Tests;

/// <summary>照合する文書の読み方</summary>
public sealed partial class DocumentationConformanceTests
{
    /// <summary>英語の README の表の読み方</summary>
    private static readonly Readme English = new(
        "README.md",
        "## Diagnostics",
        "## Migration",
        level =>
            level switch
            {
                DiagnosticLevel.Error => "Error",
                DiagnosticLevel.Warning => "Warning",
                DiagnosticLevel.Info => "Info",
                DiagnosticLevel.Disabled => "Off by default",
                DiagnosticLevel.Suppression => "Suppression",
            },
        "## Features",
        "## Limitations",
        "## Usage",
        "### Union",
        provision =>
            provision switch
            {
                Provision.ByLanguage => "language",
                Provision.ByLibrary => "library",
                Provision.ByAlternative => "alternative",
                Provision.Impossible => "impossible",
            }
    );

    /// <summary>日本語の README の表の読み方</summary>
    private static readonly Readme Japanese = new(
        "README.ja.md",
        "## 診断",
        "## 移行",
        level =>
            level switch
            {
                DiagnosticLevel.Error => "Error",
                DiagnosticLevel.Warning => "Warning",
                DiagnosticLevel.Info => "Info",
                DiagnosticLevel.Disabled => "既定で無効",
                DiagnosticLevel.Suppression => "抑止",
            },
        "## 機能",
        "## 制約",
        "## 使い方",
        "### Union",
        provision =>
            provision switch
            {
                Provision.ByLanguage => "言語",
                Provision.ByLibrary => "ライブラリ",
                Provision.ByAlternative => "代替",
                Provision.Impossible => "不可能",
            }
    );

    /// <summary>照合する README</summary>
    private static readonly Readme[] Readmes = [English, Japanese];

    /// <summary>変更履歴の埋め込みの名前</summary>
    private const string Changelog = "CHANGELOG.md";

    /// <summary>仕様の全ての診断</summary>
    private static IEnumerable<DiagnosticSpec> Diagnostics =>
        Catalog.Current.Diagnostics.Select(entry => entry.Value);

    /// <summary>仕様の全ての能力</summary>
    private static IEnumerable<Capability> Capabilities =>
        Catalog.Current.Capabilities.Select(entry => entry.Value);

    /// <summary>集合の表示</summary>
    /// <param name="items">要素</param>
    /// <returns>昇順に並べた要素</returns>
    private static string Show(IEnumerable<string> items) =>
        $"{{{string.Join(", ", items.Order(StringComparer.Ordinal))}}}";
}
