using System.Globalization;
using System.Net;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Specification.Tests;

/// <summary>参照の文書の取得が相手の速度の意思と時間の上限に従うことの局所の HTTP の相手での確認</summary>
public sealed partial class RefreshClientTests
{
    private const string Token = "typemodeling-dotnet-refresh-references";
    private const string AllowAll = "User-agent: *\nDisallow:\n";
    private static readonly TimeSpan Waited = TimeSpan.FromMilliseconds(900);

    /// <summary>robots.txt の 429 の待ちが上限を超えるときの文書の取得の無い停止</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Robots_429_with_a_wait_beyond_the_limit_stops_before_any_document()
    {
        await using var peer = new FakePeer(
            (path, _) =>
                path == "/robots.txt"
                    ? Reply.Of(429, "", ("Retry-After", "120"))
                    : Reply.Of(200, "body")
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<InvalidOperationException>();
        await Assert.That(string.Join(",", peer.Paths)).IsEqualTo("/robots.txt");
    }

    /// <summary>robots.txt の 429 の待ちが上限の内のときの待った後の読み直しとその規則への従い</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Robots_429_within_the_limit_is_read_again_after_the_wait_and_then_obeyed()
    {
        await using var peer = new FakePeer(
            (path, count) =>
                (path, count) switch
                {
                    ("/robots.txt", 0) => Reply.Of(429, "", ("Retry-After", "1")),
                    ("/robots.txt", _) => Reply.Of(200, "User-agent: *\nDisallow: /private\n"),
                    _ => Reply.Of(200, "secret"),
                }
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert
            .That(async () => await client.Get(peer.At("/private/a")))
            .Throws<InvalidOperationException>();
        var times = peer.Times("/robots.txt");
        await Assert.That(string.Join(",", peer.Paths)).IsEqualTo("/robots.txt,/robots.txt");
        await Assert.That(times[1] - times[0]).IsGreaterThanOrEqualTo(Waited);
    }

    /// <summary>文書の 429 の HTTP 日時の Retry-After までの待ちと待った後の取得</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Document_429_with_an_http_date_is_waited_for_and_then_fetched()
    {
        await using var peer = new FakePeer(
            (path, count) =>
                (path, count) switch
                {
                    ("/robots.txt", _) => Reply.Of(200, AllowAll),
                    ("/doc", 0) => Reply.Of(
                        429,
                        "",
                        ("Retry-After", HttpDate(TimeSpan.FromSeconds(3)))
                    ),
                    _ => Reply.Of(200, "body"),
                }
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert.That(await client.Get(peer.At("/doc"))).IsEqualTo("body");
        var times = peer.Times("/doc");
        await Assert.That(times[1] - times[0]).IsGreaterThanOrEqualTo(Waited);
    }

    /// <summary>残りの回数が 0 で復帰時刻が待ちの上限より先の相手への次の要求の不送信</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task An_exhausted_quota_with_a_distant_reset_stops_the_next_request()
    {
        var reset = DateTimeOffset
            .UtcNow.AddHours(1)
            .ToUnixTimeSeconds()
            .ToString(CultureInfo.InvariantCulture);
        await using var peer = new FakePeer(
            (path, _) =>
                path == "/robots.txt"
                    ? Reply.Of(200, AllowAll)
                    : Reply.Of(
                        200,
                        "body",
                        ("x-ratelimit-remaining", "0"),
                        ("x-ratelimit-reset", reset)
                    )
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert.That(await client.Get(peer.At("/a"))).IsEqualTo("body");
        await Assert
            .That(async () => await client.Get(peer.At("/b")))
            .Throws<InvalidOperationException>();
        await Assert.That(string.Join(",", peer.Paths)).IsEqualTo("/robots.txt,/a");
    }

    /// <summary>残りの回数が 0 の 403 での復帰時刻までの待ちと待った後の取得</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Forbidden_with_an_exhausted_quota_waits_for_the_reset_and_then_fetches()
    {
        // 秒の単位の切り捨てでも Waited を超える待ち
        var reset = DateTimeOffset
            .UtcNow.AddSeconds(3)
            .ToUnixTimeSeconds()
            .ToString(CultureInfo.InvariantCulture);
        await using var peer = new FakePeer(
            (path, count) =>
                (path, count) switch
                {
                    ("/robots.txt", _) => Reply.Of(200, AllowAll),
                    ("/doc", 0) => Reply.Of(
                        403,
                        "",
                        ("x-ratelimit-remaining", "0"),
                        ("x-ratelimit-reset", reset)
                    ),
                    _ => Reply.Of(200, "body", ("x-ratelimit-remaining", "59")),
                }
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert.That(await client.Get(peer.At("/doc"))).IsEqualTo("body");
        var times = peer.Times("/doc");
        await Assert.That(times[1] - times[0]).IsGreaterThanOrEqualTo(Waited);
    }

    /// <summary>応答を返さない相手での応答のヘッダーの上限の時間での時間切れ</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_peer_that_never_answers_times_out_at_the_response_limit()
    {
        await using var peer = new FakePeer((_, _) => Reply.Stall);
        using var client = new PoliteClient(
            Policy(peer) with
            {
                ResponseTimeout = TimeSpan.FromMilliseconds(500),
            },
            TextWriter.Null
        );
        var started = DateTimeOffset.UtcNow;

        await Assert.That(async () => await client.Get(peer.At("/doc"))).Throws<TimeoutException>();
        await Assert.That(DateTimeOffset.UtcNow - started).IsLessThan(TimeSpan.FromSeconds(10));
    }

    private static RefreshPolicy Policy(params FakePeer[] peers) =>
        new()
        {
            ProductToken = Token,
            Contact = "+https://example.invalid/contact",
            AllowedOrigins = peers.Select(peer => peer.Origin).ToHashSet(StringComparer.Ordinal),
            AllowsAddress = IPAddress.IsLoopback,
            MaxWait = TimeSpan.FromSeconds(5),
            DocumentMaxBytes = 64 * 1024,
            RobotsMaxBytes = 1024,
        };

    private static string HttpDate(TimeSpan after) =>
        (DateTimeOffset.UtcNow + after).ToString("r", CultureInfo.InvariantCulture);
}
