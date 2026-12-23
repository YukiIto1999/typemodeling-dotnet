using System.Text.RegularExpressions;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;
using static TypeModeling.Specification.Tests.DocumentFixture;

namespace TypeModeling.Specification.Tests;

/// <summary>README の移行の表と手順が仕様の移行の前後の形と一致することの確認</summary>
public sealed partial class DocumentationConformanceTests
{
    /// <summary>診断の ID ごとのその診断の code fix が行う移行
    /// 撤去した形の移行を含む一覧</summary>
    private static ILookup<string, Migration> MigrationsByDiagnostic =>
        Capabilities
            .SelectMany(capability => capability.Migrations)
            .SelectMany(migration =>
                migration.Fix.Fixes.Select(diagnostic => (diagnostic.Id, Migration: migration))
            )
            .Concat(
                Capabilities
                    .SelectMany(capability => capability.RetiredForms)
                    .Select(retired => (retired.Diagnostic.Id, retired.Migration))
            )
            .ToLookup(pair => pair.Id, pair => pair.Migration);

    /// <summary>
    /// README の移行の表による各診断の書き換えのその診断の移行のどれかの前後の形の差の向きでの表示
    /// 前の欄: 前の形にだけある語を全て含み後の形にだけある語を全ては含まない欄
    /// 後の欄: その逆
    /// 手順の dotnet format のコマンドによる最も新しい言語の版で現れる書き換えのちょうど一度ずつの列挙
    /// 同じ .Value を外す書き換えのうち入れ子の switch の深いものの浅いものより前の別のコマンドでの適用
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task The_migration_tables_show_each_rewrite_in_the_direction_of_its_forms_and_order_overlapping_commands()
    {
        var migrations = MigrationsByDiagnostic;
        var breaches = new List<string>();
        foreach (var readme in Readmes)
        {
            var section = Section(Document(readme.Resource), readme.MigrationHeading);
            var rows = Rows(readme.Resource, section, 4, breaches)
                .Where(row => migrations.Contains(row[0]));
            breaches.AddRange(
                from row in rows
                let before = Words(string.Join(" ", CodeSpans(row[2])))
                let after = Words(string.Join(" ", CodeSpans(row[3])))
                where !migrations[row[0]].Any(migration => Shows(migration, before, after))
                select $"{readme.Resource} {row[0]}: 前の語 {Show(before)} と後の語 {Show(after)} が、仕様の移行のどの前後の形の差とも合わない"
            );
            breaches.AddRange(CommandBreaches(readme.Resource, section, migrations));
        }

        await Assert.That(string.Join("\n", breaches)).IsEmpty();
    }

    /// <summary>移行の表の行の前後の欄の語が移行の前後の形の差の向きを示すか</summary>
    /// <param name="migration">移行</param>
    /// <param name="before">前の欄の語</param>
    /// <param name="after">後の欄の語</param>
    /// <returns>前の形にだけある語を前の欄が全て含み後の欄が全ては含まず後の形にだけある語がその逆のときの true</returns>
    private static bool Shows(Migration migration, HashSet<string> before, HashSet<string> after)
    {
        var removed = Removed(migration);
        var added = Words(Code(migration.To));
        added.ExceptWith(Words(Code(migration.From)));
        return removed.Count + added.Count > 0
            && removed.IsSubsetOf(before)
            && added.IsSubsetOf(after)
            && !(removed.Count > 0 && removed.IsSubsetOf(after))
            && !(added.Count > 0 && added.IsSubsetOf(before));
    }

    /// <summary>移行の前の形にだけある語</summary>
    /// <param name="migration">移行</param>
    /// <returns>前の形にあり後の形に無い語</returns>
    private static HashSet<string> Removed(Migration migration)
    {
        var removed = Words(Code(migration.From));
        removed.ExceptWith(Words(Code(migration.To)));
        return removed;
    }

    /// <summary>移行の手順の dotnet format のコマンドの食い違い</summary>
    /// <param name="resource">文書の file 名</param>
    /// <param name="section">移行の節の本文</param>
    /// <param name="migrations">診断の ID ごとの移行</param>
    /// <returns>挙げる書き換えの過不足と当てる順の食い違い</returns>
    private static IEnumerable<string> CommandBreaches(
        string resource,
        string section,
        ILookup<string, Migration> migrations
    )
    {
        var newest = SupportRange.LanguageVersions[^1];
        var expected = migrations
            .Where(group => group.Min(migration => migration.To.Requires) == newest)
            .Select(group => group.Key)
            .ToList();
        var commands = section
            .Split('\n')
            .Where(line => line.Contains("--diagnostics", StringComparison.Ordinal))
            .Select(MentionedIds)
            .ToList();
        var position = commands
            .SelectMany((ids, index) => ids.Select(id => (Id: id, Index: index)))
            .DistinctBy(pair => pair.Id)
            .ToDictionary(pair => pair.Id, pair => pair.Index);
        var depths = expected
            .Select(id =>
                (
                    Id: id,
                    Unwrapping: migrations[id]
                        .Where(migration => Removed(migration).Contains(".Value"))
                        .ToList()
                )
            )
            .Where(pair => pair.Unwrapping.Count > 0)
            .ToDictionary(
                pair => pair.Id,
                pair =>
                    pair.Unwrapping.Max(migration => SwitchKeyword().Count(Code(migration.From)))
            );
        return SetBreaches(resource, "dotnet format", commands.SelectMany(ids => ids), expected)
            .Concat(
                from outer in depths
                from inner in depths
                where outer.Value > inner.Value
                where
                    position.TryGetValue(outer.Key, out var first)
                    && position.TryGetValue(inner.Key, out var second)
                    && first >= second
                select $"{resource} dotnet format: 入れ子の .Value を外す {outer.Key} を、{inner.Key} より前の別のコマンドで当てない"
            );
    }

    /// <summary>形の代表の書き方のうち注釈の前のコード</summary>
    /// <param name="form">形</param>
    /// <returns>コードの後の括弧の注釈・句点・comment・日本語の説明を除いた書き方</returns>
    private static string Code(Form form) =>
        ExampleCommentary().Match(form.Example) is { Success: true } commentary
            ? form.Example[..commentary.Index]
            : form.Example;

    /// <summary>コードの形を分ける語</summary>
    /// <param name="code">コード</param>
    /// <returns>属性(型引数の有無を区別する)・.Value の access・宣言と式の keyword</returns>
    private static HashSet<string> Words(string code) =>
        FormWord().Matches(code).Select(Word).ToHashSet(StringComparer.Ordinal);

    /// <summary>形を分ける語の比べる形</summary>
    /// <param name="match">語の一致</param>
    /// <returns>属性の名前と型引数の有無か一致した文字列</returns>
    private static string Word(Match match)
    {
        if (!match.Groups["attribute"].Success)
            return match.Value;

        var generic = match.Groups["generic"].Success ? "<>" : "";
        return $"[{match.Groups["attribute"].Value}{generic}]";
    }

    /// <summary>形の代表の書き方のコードの後の注釈の始まり</summary>
    /// <returns>閉じ括弧か文の終わりの直後の括弧・句点・comment・… 以外の ASCII でない文字の正規表現</returns>
    [GeneratedRegex(@"(?<=[};])\(|。|//|[^\x00-\x7F…]")]
    private static partial Regex ExampleCommentary();

    /// <summary>形を分ける語</summary>
    /// <returns>属性・.Value の access・keyword の正規表現</returns>
    [GeneratedRegex(
        @"\[(?<attribute>\w+)(?<generic><[^\]]*>)?\]|\.Value\b|(?<![\w.])(?:closed|union|record|class|struct|enum|partial|sealed|abstract|static|private|void|new|with)(?!\w)"
    )]
    private static partial Regex FormWord();

    /// <summary>switch の keyword</summary>
    /// <returns>正規表現</returns>
    [GeneratedRegex(@"\bswitch\b")]
    private static partial Regex SwitchKeyword();
}
