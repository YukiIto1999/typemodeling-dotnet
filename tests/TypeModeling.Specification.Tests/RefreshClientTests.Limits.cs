using System.Net;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Specification.Tests;

/// <summary>受信の大きさの上限と廃止の告知と未知の項目の受信ごとの書き出しの確認</summary>
public sealed partial class RefreshClientTests
{
    /// <summary>Content-Length の無い上限を超える文書の本文の受信の途中での停止</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_document_body_beyond_the_limit_stops_the_transfer()
    {
        await using var peer = new FakePeer(
            (path, _) =>
                path == "/robots.txt" ? Reply.Of(200, AllowAll) : Reply.Endless(1024 * 1024)
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<InvalidDataException>();
    }

    /// <summary>上限を超える robots.txt の本文での文書の取得の無い停止</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_robots_body_beyond_the_limit_stops_before_any_document()
    {
        await using var peer = new FakePeer(
            (path, _) => path == "/robots.txt" ? Reply.Endless(64 * 1024) : Reply.Of(200, "body")
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<InvalidDataException>();
        await Assert.That(string.Join(",", peer.Paths)).IsEqualTo("/robots.txt");
    }

    /// <summary>Sunset の付いた 410 での告知の失敗の前の書き出しと状態を持つ失敗と終了コード 1</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Gone_with_a_sunset_reports_the_notice_and_the_failure()
    {
        const string sunset = "Wed, 30 Jun 2027 23:59:59 GMT";
        await using var peer = new FakePeer(
            (path, _) =>
                path == "/robots.txt"
                    ? Reply.Of(200, AllowAll)
                    : Reply.Of(410, "", ("Sunset", sunset))
        );
        using var log = new StringWriter();
        using var client = new PoliteClient(Policy(peer), log);

        var failure = await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<HttpRequestException>();
        await Assert.That(failure!.StatusCode).IsEqualTo(HttpStatusCode.Gone);
        await Assert.That(log.ToString()).Contains($"{peer.Origin}/doc: Sunset: {sunset}");
        await Assert.That(client.ExitCode).IsEqualTo(1);
    }

    /// <summary>未知の項目の名前と送り手の読み手の失敗の前の書き出し
    /// 例: 必須の項目の改名</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Unknown_json_members_are_recorded_before_the_reader_fails()
    {
        await using var peer = new FakePeer(
            (path, _) =>
                path == "/robots.txt"
                    ? Reply.Of(200, AllowAll)
                    : Reply.Of(200, """{"releases":["1.0.0"]}""")
        );
        using var log = new StringWriter();
        using var client = new PoliteClient(Policy(peer), log);

        var index = await client.GetJson(peer.At("/index.json"), null, ["versions"]);

        await Assert.That(() => index.GetProperty("versions")).Throws<KeyNotFoundException>();
        await Assert.That(log.ToString()).Contains($"{peer.Origin}/index.json: releases");
        await Assert.That(log.ToString()).DoesNotContain("1.0.0");
    }
}
