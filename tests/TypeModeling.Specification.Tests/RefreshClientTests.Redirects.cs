using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Specification.Tests;

/// <summary>転送先ごとの相手の一覧と robots.txt と接続先の判定の確認</summary>
public sealed partial class RefreshClientTests
{
    /// <summary>相手の一覧に無い origin への転送の不追従</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_redirect_to_an_origin_outside_the_allowlist_is_not_followed()
    {
        await using var outside = new FakePeer(
            (path, _) => path == "/robots.txt" ? Reply.Of(404) : Reply.Of(200, "outside")
        );
        await using var peer = new FakePeer(
            (path, _) =>
                path == "/robots.txt"
                    ? Reply.Of(200, AllowAll)
                    : Reply.Redirect(302, outside.At("/doc").AbsoluteUri)
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<InvalidOperationException>();
        await Assert.That(outside.Paths).IsEmpty();
    }

    /// <summary>robots.txt が禁じる path への同じ相手の中の転送の不追従</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_redirect_to_a_path_robots_disallows_is_not_followed()
    {
        await using var peer = new FakePeer(
            (path, _) =>
                path switch
                {
                    "/robots.txt" => Reply.Of(200, "User-agent: *\nDisallow: /private\n"),
                    "/doc" => Reply.Redirect(301, "/private/a"),
                    _ => Reply.Of(200, "secret"),
                }
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<InvalidOperationException>();
        await Assert.That(string.Join(",", peer.Paths)).IsEqualTo("/robots.txt,/doc");
    }

    /// <summary>一覧にある別の origin への転送での転送先の robots.txt の先の読み取りとその規則への従い</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_redirect_to_another_allowed_origin_obeys_its_robots()
    {
        await using var other = new FakePeer(
            (path, _) =>
                path == "/robots.txt"
                    ? Reply.Of(200, "User-agent: *\nDisallow: /doc\n")
                    : Reply.Of(200, "other")
        );
        await using var peer = new FakePeer(
            (path, _) =>
                path == "/robots.txt"
                    ? Reply.Of(200, AllowAll)
                    : Reply.Redirect(307, other.At("/doc").AbsoluteUri)
        );
        using var client = new PoliteClient(Policy(peer, other), TextWriter.Null);

        await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<InvalidOperationException>();
        await Assert.That(string.Join(",", other.Paths)).IsEqualTo("/robots.txt");
    }

    /// <summary>上限の回数を超える転送の連なりでの停止</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_redirect_chain_beyond_the_limit_stops()
    {
        await using var peer = new FakePeer(
            (path, count) =>
                path == "/robots.txt"
                    ? Reply.Of(200, AllowAll)
                    : Reply.Redirect(302, $"/loop{count}")
        );
        using var client = new PoliteClient(
            Policy(peer) with
            {
                MaxRedirects = 3,
            },
            TextWriter.Null
        );

        await Assert
            .That(async () => await client.Get(peer.At("/loop")))
            .Throws<InvalidOperationException>();
        await Assert.That(peer.Paths.Count(path => path != "/robots.txt")).IsEqualTo(4);
    }

    /// <summary>robots.txt の同じ相手の中の転送の追従と転送先の規則の元の相手への適用</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_robots_redirect_is_followed_and_its_rules_apply()
    {
        await using var peer = new FakePeer(
            (path, _) =>
                path switch
                {
                    "/robots.txt" => Reply.Redirect(301, "/moved/robots.txt"),
                    "/moved/robots.txt" => Reply.Of(200, "User-agent: *\nDisallow: /doc\n"),
                    _ => Reply.Of(200, "body"),
                }
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<InvalidOperationException>();
        await Assert.That(string.Join(",", peer.Paths)).IsEqualTo("/robots.txt,/moved/robots.txt");
    }

    /// <summary>相手の一覧に無い origin への robots.txt の転送の不追従と文書の取得の無い停止</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_robots_redirect_outside_the_allowlist_stops_without_any_document()
    {
        await using var outside = new FakePeer((_, _) => Reply.Of(200, AllowAll));
        await using var peer = new FakePeer(
            (path, _) =>
                path == "/robots.txt"
                    ? Reply.Redirect(302, outside.At("/robots.txt").AbsoluteUri)
                    : Reply.Of(200, "body")
        );
        using var client = new PoliteClient(Policy(peer), TextWriter.Null);

        await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<InvalidOperationException>();
        await Assert.That(outside.Paths).IsEmpty();
        await Assert.That(string.Join(",", peer.Paths)).IsEqualTo("/robots.txt");
    }

    /// <summary>一覧にある相手でも名前解決の結果が公開の address でないときの接続の拒否</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task An_allowed_origin_resolving_to_a_private_address_is_not_contacted()
    {
        await using var peer = new FakePeer((_, _) => Reply.Of(200, AllowAll));
        using var client = new PoliteClient(
            Policy(peer) with
            {
                AllowsAddress = PublicAddress.Is,
            },
            TextWriter.Null
        );

        await Assert
            .That(async () => await client.Get(peer.At("/doc")))
            .Throws<InvalidOperationException>();
        await Assert.That(peer.Paths).IsEmpty();
    }
}
