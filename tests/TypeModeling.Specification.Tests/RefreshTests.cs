using System.Net;
using System.Text.Json;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Specification.Tests;

/// <summary>参照の文書を取得する script が取得先の取り決めを守り外部の応答を検めて読むことの確認</summary>
public sealed class RefreshTests
{
    private const string Token = "typemodeling-dotnet-refresh-references";

    /// <summary>
    /// product token の group があるときのそれだけへの従いと * の group の読み飛ばし
    /// path の最も長く一致する規則への従い
    /// 同じ長さのときの allow への従い
    /// * は任意の並び・末尾の $ は path の終わりへの合い
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Robots_follow_the_group_of_the_token_and_the_longest_match()
    {
        const string text = """
            User-agent: *
            Disallow: /

            # 名前の大小は区別しない
            User-agent: other
            User-Agent: TypeModeling-Dotnet-Refresh-References
            Disallow: /1.
            Allow: /1.$
            Disallow: /private/*.html$
            Allow: /private/open
            Disallow: /private/open
            Disallow:
            """;
        var rules = RobotsRules.Parse(text, Token);

        await Assert
            .That(Allowed(rules, "/stable/std/option/enum.Option.html", "/1.92.0/std/", "/1.", "/private/a.html", "/private/a.htmlx", "/private/open", "/robots.txt"))
            .IsEqualTo("/stable/std/option/enum.Option.html,/1.,/private/a.htmlx,/private/open,/robots.txt");
    }

    /// <summary>product token の group が無いときの * の group への従いとどちらも無いときの全ての許可</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Robots_fall_back_to_the_star_group_and_then_allow_everything()
    {
        var star = RobotsRules.Parse("User-agent: someone\nDisallow: /\n\nUser-agent: *\nDisallow: /search\n", Token);
        var none = RobotsRules.Parse("User-agent: someone\nDisallow: /\n", Token);

        await Assert.That(Allowed(star, "/search?q=1", "/docs")).IsEqualTo("/docs");
        await Assert.That(Allowed(none, "/search", "/docs")).IsEqualTo("/search,/docs");
    }

    /// <summary>RFC 9309 §2.2 の EOL の CR と LF と CRLF の全ての行末としての扱い</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Robots_end_lines_at_cr_lf_and_crlf()
    {
        var cr = RobotsRules.Parse("User-agent: *\rDisallow: /stable/\r", Token);
        var mixed = RobotsRules.Parse("User-agent: *\r\nDisallow: /a\nDisallow: /b\rDisallow: /c", Token);

        await Assert.That(Allowed(cr, "/stable/std/", "/beta/")).IsEqualTo("/beta/");
        await Assert.That(Allowed(mixed, "/a", "/b", "/c", "/d")).IsEqualTo("/d");
    }

    /// <summary>ループバックとプライベートとリンクローカルと予約済みと文書用の address の拒否と公開の address の許可</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Only_public_addresses_are_allowed_after_resolution()
    {
        IPAddress[] refused =
        [
            V4(127, 0, 0, 1), V4(10, 1, 2, 3), V4(172, 16, 0, 1), V4(192, 168, 1, 1), V4(169, 254, 169, 254), V4(100, 64, 0, 1), V4(0, 0, 0, 0),
            V4(198, 51, 100, 7), V4(224, 0, 0, 1), V4(255, 255, 255, 255), V6(1), V6(0), V4(127, 0, 0, 1).MapToIPv6(), V4(10, 0, 0, 1).MapToIPv6(),
            V6(1, 0xfe80), V6(1, 0xfc00), V6(1, 0xfd12), V6(1, 0xff02), V6(1, 0x2001, 0x0db8), V6(1, 0x2001), V6(1, 0x2002, 0x0a00, 0x0001),
        ];
        IPAddress[] allowed = [V4(140, 82, 112, 3), V4(151, 101, 1, 69), V6(0x1111, 0x2606, 0x4700), V4(140, 82, 112, 3).MapToIPv6()];

        await Assert.That(refused.Where(PublicAddress.Is)).IsEmpty();
        await Assert.That(allowed.Where(address => !PublicAddress.Is(address))).IsEmpty();
    }

    /// <summary>外部から読んだ commit と版と repository の形の外れの拒否</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Malformed_external_values_are_refused_before_entering_a_location()
    {
        const string commit = "0123456789abcdef0123456789abcdef01234567";

        await Assert.That(RefreshLocations.Commit(commit)).IsEqualTo(commit);
        await Assert.That(RefreshLocations.StableVersion("1.92.0")).IsEqualTo("1.92.0");
        await Assert.That(RefreshLocations.RepositoryOf(Web(Uri.UriSchemeHttps, "github.com", "dotnet/fsharp.git"))).IsEqualTo("dotnet/fsharp");
        await Assert.That(() => RefreshLocations.Commit($"{commit}&x=1")).Throws<FormatException>();
        await Assert.That(() => RefreshLocations.Commit($"{commit}\n")).Throws<FormatException>();
        await Assert.That(() => RefreshLocations.StableVersion("1.92.0&ref=main")).Throws<FormatException>();
        await Assert.That(() => RefreshLocations.StableVersion("1.92.0#x")).Throws<FormatException>();
        await Assert.That(() => RefreshLocations.Repository("dotnet/..")).Throws<FormatException>();
        await Assert.That(() => RefreshLocations.Repository("dotnet/fsharp/../x")).Throws<FormatException>();
        await Assert.That(() => RefreshLocations.RepositoryOf(Web(Uri.UriSchemeHttps, "example.com", "dotnet/fsharp"))).Throws<FormatException>();
        await Assert.That(() => RefreshLocations.RepositoryOf(Web(Uri.UriSchemeHttp, "github.com", "dotnet/fsharp"))).Throws<FormatException>();
    }

    /// <summary>path の節ごとと query の値ごとの符号化による URL の構造の保持</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Location_segments_and_query_values_are_encoded_one_by_one()
    {
        const string commit = "0123456789abcdef0123456789abcdef01234567";
        var contents = RefreshLocations.GitHubRepositoryApi("rust-lang/rust", "contents", "src", "doc", "reference");
        var query = RefreshLocations.WithQuery(contents, "ref", "1.0&ref=main#top");

        await Assert
            .That(RefreshLocations.Raw("dotnet/docs", commit, "docs/a b?c#d.md").AbsoluteUri)
            .IsEqualTo($"https://raw.githubusercontent.com/dotnet/docs/{commit}/docs/a%20b%3Fc%23d.md");
        await Assert.That(query.AbsolutePath).IsEqualTo("/repos/rust-lang/rust/contents/src/doc/reference");
        await Assert.That(query.Query).IsEqualTo("?ref=1.0%26ref%3Dmain%23top");
        await Assert.That(query.Fragment).IsEmpty();
        await Assert.That(() => RefreshLocations.Raw("dotnet/docs", commit, "docs/../secret")).Throws<FormatException>();
    }

    /// <summary>同じ名前の項目を持つ JSON の入れ子の object でも値を選ばない拒否</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task External_json_rejects_duplicate_members()
    {
        string[] known = ["tag_name", "author"];

        await Assert.That(() => ExternalJson.Read("""{"tag_name":"1.0.0","tag_name":"9.9.9"}""", known)).Throws<JsonException>();
        await Assert.That(() => ExternalJson.Read("""{"author":{"login":"a","login":"b"}}""", known)).Throws<JsonException>();
    }

    /// <summary>知らない最上位の項目の本文の順の名前だけの戻り値と知っている項目の値の読める形</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task External_json_names_the_unknown_members()
    {
        var (root, unknown) = ExternalJson.Read("""{"zeta":1,"tag_name":"1.92.0","alpha":{"x":2}}""", ["tag_name"]);

        await Assert.That(root.GetProperty("tag_name").GetString()).IsEqualTo("1.92.0");
        await Assert.That(string.Join(",", unknown)).IsEqualTo("zeta,alpha");
    }

    /// <summary>Deprecation と Sunset のヘッダーと rel に deprecation か sunset を含む Link だけの告知としての扱い</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Retirement_notices_come_from_deprecation_sunset_and_their_links()
    {
        var headers = new Dictionary<string, IEnumerable<string>>(StringComparer.Ordinal)
        {
            ["deprecation"] = ["@1735689600"],
            ["Sunset"] = ["Wed, 30 Jun 2027 23:59:59 GMT"],
            ["Link"] = ["<https://example.com/next>; rel=\"next\"", "<https://example.com/policy>; rel=\"alternate sunset\""],
            ["Server"] = ["github.com"],
        };

        await Assert
            .That(RetirementNotice.Describe(headers))
            .IsEqualTo("deprecation: @1735689600; Sunset: Wed, 30 Jun 2027 23:59:59 GMT; Link: <https://example.com/policy>; rel=\"alternate sunset\"");
        await Assert
            .That(RetirementNotice.Describe(new Dictionary<string, IEnumerable<string>>(StringComparer.Ordinal) { ["Link"] = ["<https://example.com/sunset>; rel=next"] }))
            .IsNull();
    }

    /// <summary>rustdoc の page の channel の rustdoc-vars の data-channel からの読み取りと無いときの null</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task RustDoc_channel_comes_from_the_rustdoc_vars()
    {
        const string page = """<html><head><meta name="rustdoc-vars" data-root-path="../../" data-channel="1.92.0" data-search-js="search.js"></head></html>""";

        await Assert.That(RustDocOutline.Channel(page)).IsEqualTo("1.92.0");
        await Assert.That(RustDocOutline.Channel("""<meta name="rustdoc-vars" xdata-channel="1.0.0">""")).IsNull();
        await Assert.That(RustDocOutline.Channel("<html></html>")).IsNull();
    }

    private static string Allowed(RobotsRules rules, params string[] paths) => string.Join(",", paths.Where(rules.Allows));

    private static IPAddress V4(byte a, byte b, byte c, byte d) => new([a, b, c, d]);

    // 先頭の 16 bit の組の並びと末尾の 16 bit の組からの IPv6 の address
    private static IPAddress V6(ushort tail, params ushort[] head)
    {
        var bytes = new byte[16];
        for (var index = 0; index < head.Length; index++)
        {
            bytes[index * 2] = (byte)(head[index] >> 8);
            bytes[(index * 2) + 1] = (byte)head[index];
        }

        bytes[14] = (byte)(tail >> 8);
        bytes[15] = (byte)tail;
        return new IPAddress(bytes);
    }

    private static Uri Web(string scheme, string host, string path) => new UriBuilder(scheme, host) { Path = path }.Uri;
}
