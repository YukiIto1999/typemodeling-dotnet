using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.DocumentFixture;

namespace TypeModeling.Specification.Tests;

/// <summary>利用者向けの文書の診断と移行の記述が、仕様のカタログと一致することの確認</summary>
/// <remarks>
/// 文書は test の assembly に埋め込んだ README.md、README.ja.md、CHANGELOG.md を読む。
/// 失敗の出力に食い違いを全て並べるため、一つの文字列にして比べる
/// </remarks>
public sealed class DocumentationConformanceTests
{
    /// <summary>英語の README の表の読み方</summary>
    private static readonly Readme English = new(
        "README.md",
        "## Diagnostics",
        "## Migration",
        level => level switch
        {
            DiagnosticLevel.Error => "Error",
            DiagnosticLevel.Warning => "Warning",
            DiagnosticLevel.Info => "Info",
            DiagnosticLevel.Disabled => "Off by default",
            DiagnosticLevel.Suppression => "Suppression",
        });

    /// <summary>日本語の README の表の読み方</summary>
    private static readonly Readme Japanese = new(
        "README.ja.md",
        "## 診断",
        "## 移行",
        level => level switch
        {
            DiagnosticLevel.Error => "Error",
            DiagnosticLevel.Warning => "Warning",
            DiagnosticLevel.Info => "Info",
            DiagnosticLevel.Disabled => "既定で無効",
            DiagnosticLevel.Suppression => "抑止",
        });

    /// <summary>照合する README</summary>
    private static readonly Readme[] Readmes = [English, Japanese];

    /// <summary>変更履歴の埋め込みの名前</summary>
    private const string Changelog = "CHANGELOG.md";

    /// <summary>仕様の全ての診断</summary>
    private static IEnumerable<DiagnosticSpec> Diagnostics => Catalog.Current.Diagnostics.Select(entry => entry.Value);

    /// <summary>
    /// README の診断の表は、廃止していない診断をちょうど一行ずつ挙げ、仕様の既定の重大度を書く。
    /// 仕様が言語の診断の対応を持てばその ID を書き、持たなければ言語の診断の ID を書かない
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_diagnostic_tables_list_each_published_diagnostic_with_its_severity_and_counterpart()
    {
        var published = Diagnostics.Where(diagnostic => diagnostic.Lifecycle is not Lifecycle.Removed).ToDictionary(diagnostic => diagnostic.Id);
        var breaches = new List<string>();
        foreach (var readme in Readmes)
        {
            var rows = Rows(readme.Resource, Section(Document(readme.Resource), readme.DiagnosticsHeading), 4, breaches);
            breaches.AddRange(SetBreaches(readme.Resource, readme.DiagnosticsHeading, rows.Select(row => row[0]), published.Keys));
            foreach (var row in rows.Where(row => published.ContainsKey(row[0])))
            {
                var diagnostic = published[row[0]];
                var level = readme.Level(diagnostic.DefaultLevel);
                if (row[1] != level)
                    breaches.Add($"{readme.Resource} {row[0]}: 重大度が {row[1]}、仕様は {level}");

                var counterpartBreached = diagnostic.LanguageCounterpart is { } counterpart
                    ? !row[3].Contains(counterpart, StringComparison.Ordinal)
                    : CompilerDiagnostic().IsMatch(row[3]);
                if (counterpartBreached)
                    breaches.Add($"{readme.Resource} {row[0]}: C# の対応が {row[3]}、仕様は {diagnostic.LanguageCounterpart ?? "なし"}");
            }
        }

        await Assert.That(string.Join("\n", breaches)).IsEmpty();
    }

    /// <summary>日本語の README の診断の表は、各診断の規則を仕様の表題のまま書く</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_Japanese_diagnostic_table_states_each_rule_by_its_title()
    {
        var titles = Diagnostics.ToDictionary(diagnostic => diagnostic.Id, diagnostic => diagnostic.Title);
        var breaches = new List<string>();
        var rows = Rows(Japanese.Resource, Section(Document(Japanese.Resource), Japanese.DiagnosticsHeading), 4, breaches);
        foreach (var row in rows.Where(row => titles.ContainsKey(row[0])))
        {
            var rule = row[2].Replace("`", "", StringComparison.Ordinal);
            if (rule != titles[row[0]])
                breaches.Add($"{Japanese.Resource} {row[0]}: 規則が {rule}、仕様の表題は {titles[row[0]]}");
        }

        await Assert.That(string.Join("\n", breaches)).IsEmpty();
    }

    /// <summary>
    /// README の移行の表は、移行の code fix を持つ診断と廃止を予告する診断をちょうど一行ずつ挙げ、
    /// 書き換えた後の形が要る最も古い言語の版を書く
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_migration_tables_list_each_rewrite_with_the_oldest_version_its_result_needs()
    {
        var capabilities = Catalog.Current.Capabilities.Select(entry => entry.Value).ToList();
        var oldest = capabilities
            .SelectMany(capability => capability.Migrations)
            .SelectMany(migration => migration.Fix.Fixes.Select(diagnostic => (diagnostic.Id, migration.To.Requires)))
            .Concat(capabilities.SelectMany(capability => capability.RetiredForms).Select(retired => (retired.Notice.Id, retired.Migration.To.Requires)))
            .GroupBy(pair => pair.Id, pair => pair.Requires)
            .ToDictionary(group => group.Key, group => group.Min());
        var breaches = new List<string>();
        foreach (var readme in Readmes)
        {
            var rows = Rows(readme.Resource, Section(Document(readme.Resource), readme.MigrationHeading), 4, breaches);
            breaches.AddRange(SetBreaches(readme.Resource, readme.MigrationHeading, rows.Select(row => row[0]), oldest.Keys));
            foreach (var row in rows.Where(row => oldest.ContainsKey(row[0])))
            {
                var version = VersionText(oldest[row[0]]);
                if (row[1] != version)
                    breaches.Add($"{readme.Resource} {row[0]}: 版が {row[1]}、仕様は {version}");
            }
        }

        await Assert.That(string.Join("\n", breaches)).IsEmpty();
    }

    /// <summary>
    /// 変更履歴の未出荷の節は、未出荷の全ての診断を挙げる。
    /// 廃止を予告する診断は、予告した版の節(まだ出荷していなければ未出荷の節)の Deprecated に、その版とともに書く
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_changelog_announces_each_unshipped_diagnostic_and_each_deprecation()
    {
        var changelog = Document(Changelog);
        var unreleased = Release(changelog, "Unreleased") ?? throw new InvalidOperationException($"{Changelog} に Unreleased の節が無い");
        var announced = MentionedIds(unreleased);
        var breaches = Diagnostics
            .Where(diagnostic => diagnostic.Lifecycle is Lifecycle.Unshipped && !announced.Contains(diagnostic.Id))
            .Select(diagnostic => $"{Changelog} Unreleased: {diagnostic.Id} を挙げない")
            .ToList();
        foreach (var retired in Catalog.Current.Capabilities.SelectMany(entry => entry.Value.RetiredForms))
        {
            var deprecated = Subsection(Release(changelog, retired.Since) ?? unreleased, "### Deprecated");
            if (!MentionedIds(deprecated).Contains(retired.Notice.Id) || !deprecated.Contains($"from {retired.Since}", StringComparison.Ordinal))
                breaches.Add($"{Changelog} Deprecated: {retired.Notice.Id} と from {retired.Since} を書かない");
        }

        await Assert.That(string.Join("\n", breaches)).IsEmpty();
    }

    /// <summary>文書が挙げる診断の ID は全て仕様にあり、README は廃止した診断を挙げない</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_documents_name_only_diagnostics_of_the_specification()
    {
        var known = Diagnostics.ToDictionary(diagnostic => diagnostic.Id);
        var breaches = new List<string>();
        foreach (var resource in Readmes.Select(readme => readme.Resource).Append(Changelog))
        {
            foreach (var id in MentionedIds(Document(resource)).Order(StringComparer.Ordinal))
            {
                if (!known.TryGetValue(id, out var diagnostic))
                    breaches.Add($"{resource}: {id} は仕様に無い");
                else if (resource != Changelog && diagnostic.Lifecycle is Lifecycle.Removed)
                    breaches.Add($"{resource}: 廃止した {id} を挙げる");
            }
        }

        await Assert.That(string.Join("\n", breaches)).IsEmpty();
    }
}
