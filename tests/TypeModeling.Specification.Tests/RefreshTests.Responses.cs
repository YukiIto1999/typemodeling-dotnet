using System.Text.Json;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Specification.Tests;

/// <summary>外部の JSON と応答のヘッダーと rustdoc の page を検めて読むことの確認</summary>
public sealed partial class RefreshTests
{
    /// <summary>同じ名前の項目を持つ JSON の入れ子の object でも値を選ばない拒否</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task External_json_rejects_duplicate_members()
    {
        string[] known = ["tag_name", "author"];

        await Assert
            .That(() => ExternalJson.Read("""{"tag_name":"1.0.0","tag_name":"9.9.9"}""", known))
            .Throws<JsonException>();
        await Assert
            .That(() => ExternalJson.Read("""{"author":{"login":"a","login":"b"}}""", known))
            .Throws<JsonException>();
    }

    /// <summary>知らない最上位の項目の本文の順の名前だけの戻り値と知っている項目の値の読める形</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task External_json_names_the_unknown_members()
    {
        var (root, unknown) = ExternalJson.Read(
            """{"zeta":1,"tag_name":"1.92.0","alpha":{"x":2}}""",
            ["tag_name"]
        );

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
            ["Link"] =
            [
                "<https://example.com/next>; rel=\"next\"",
                "<https://example.com/policy>; rel=\"alternate sunset\"",
            ],
            ["Server"] = ["github.com"],
        };

        await Assert
            .That(RetirementNotice.Describe(headers))
            .IsEqualTo(
                "deprecation: @1735689600; Sunset: Wed, 30 Jun 2027 23:59:59 GMT; Link: <https://example.com/policy>; rel=\"alternate sunset\""
            );
        await Assert
            .That(
                RetirementNotice.Describe(
                    new Dictionary<string, IEnumerable<string>>(StringComparer.Ordinal)
                    {
                        ["Link"] = ["<https://example.com/sunset>; rel=next"],
                    }
                )
            )
            .IsNull();
    }

    /// <summary>rustdoc の page の channel の rustdoc-vars の data-channel からの読み取りと無いときの null</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task RustDoc_channel_comes_from_the_rustdoc_vars()
    {
        const string page =
            """<html><head><meta name="rustdoc-vars" data-root-path="../../" data-channel="1.92.0" data-search-js="search.js"></head></html>""";

        await Assert.That(RustDocOutline.Channel(page)).IsEqualTo("1.92.0");
        await Assert
            .That(RustDocOutline.Channel("""<meta name="rustdoc-vars" xdata-channel="1.0.0">"""))
            .IsNull();
        await Assert.That(RustDocOutline.Channel("<html></html>")).IsNull();
    }
}
