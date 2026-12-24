using System.Net;
using System.Text;

namespace TypeModeling.Specification;

/// <summary>転送の一つずつの判定と robots.txt の読み取りと本文の受信</summary>
public sealed partial class PoliteClient
{
    private static readonly HashSet<HttpStatusCode> RedirectStatuses =
    [
        HttpStatusCode.MovedPermanently,
        HttpStatusCode.Found,
        HttpStatusCode.SeeOther,
        HttpStatusCode.TemporaryRedirect,
        HttpStatusCode.PermanentRedirect,
    ];

    /// <summary>文書の取得
    /// 転送先ごとの相手の一覧と robots.txt の判定の後の送信</summary>
    private async Task<string> Document(Uri location, string? accept, CancellationToken deadline)
    {
        var current = location;
        for (var hops = 0; hops <= policy.MaxRedirects; hops++)
        {
            await Admit(current, deadline);
            using var response = await Send(current, accept, deadline);
            if (Redirected(current, response) is not { } next)
            {
                return await Body(current, response, policy.DocumentMaxBytes, deadline);
            }

            current = next;
        }

        throw TooManyRedirects(location);
    }

    /// <summary>相手の一覧と相手の robots.txt の許す path かの判定
    /// 初めての相手での robots.txt の読み取り</summary>
    private async Task Admit(Uri location, CancellationToken deadline)
    {
        var origin = Origin(location);
        if (!robots.TryGetValue(origin, out var rules))
        {
            rules = await Robots(origin, deadline);
            robots[origin] = rules;
        }

        if (!rules.Allows(location.PathAndQuery))
        {
            throw new InvalidOperationException(
                $"{origin}/robots.txt が {policy.ProductToken} に {location.PathAndQuery} の取得を許さない"
            );
        }
    }

    /// <summary>相手の robots.txt のこの取得に当たる規則</summary>
    /// <remarks>
    /// 転送の扱いは通常の文書と別(RFC 9309 §2.3.1.2)
    /// 転送先の判定は相手の一覧だけで転送先の規則の元の相手への適用
    /// 速度の超過(429)は送信の側での待ちか停止で 4xx の許可の対象外
    /// 429 の外の 4xx での全ての許可と 5xx と届かない相手での全ての禁止とみなした停止(RFC 9309 §2.3.1.3 と §2.3.1.4)
    /// </remarks>
    private async Task<RobotsRules> Robots(string origin, CancellationToken deadline)
    {
        var start = new Uri($"{origin}/robots.txt");
        var current = start;
        for (var hops = 0; hops <= policy.MaxRedirects; hops++)
        {
            Origin(current);
            using var response = await Send(current, null, deadline);
            if (Redirected(current, response) is { } next)
            {
                current = next;
                continue;
            }

            var status = (int)response.StatusCode;
            return status switch
            {
                >= 200 and < 300 => RobotsRules.Parse(
                    await Body(current, response, policy.RobotsMaxBytes, deadline),
                    policy.ProductToken
                ),
                >= 400 and < 500 => RobotsRules.AllowAll,
                _ => throw new InvalidOperationException(
                    $"{current} が {status} を返したので取得を全て禁止とみなす"
                ),
            };
        }

        throw TooManyRedirects(start);
    }

    /// <summary>取得を許す相手の origin
    /// 一覧に無い相手と利用者の情報を持つ URL の拒否</summary>
    private string Origin(Uri location)
    {
        var origin = location.GetLeftPart(UriPartial.Authority);
        return location.UserInfo.Length == 0 && policy.AllowedOrigins.Contains(origin)
            ? origin
            : throw new InvalidOperationException(
                $"{location} の相手 {origin} が取得を許す相手の一覧に無い"
            );
    }

    private InvalidOperationException TooManyRedirects(Uri start) =>
        new($"{start} の転送が上限の {policy.MaxRedirects} 回を超える");

    private static Uri? Redirected(Uri current, HttpResponseMessage response) =>
        RedirectStatuses.Contains(response.StatusCode) && response.Headers.Location is { } target
            ? new Uri(current, target)
            : null;

    /// <summary>成功の応答の本文の上限付きの受信</summary>
    /// <remarks>
    /// 成功でない応答での状態と廃止の告知を持つ例外
    /// Content-Length が上限を超えるときの受信の前の停止
    /// 受信した byte 数が上限を超えた時点の停止
    /// </remarks>
    private static async Task<string> Body(
        Uri location,
        HttpResponseMessage response,
        long limit,
        CancellationToken deadline
    )
    {
        if (!response.IsSuccessStatusCode)
        {
            var notice = RetirementNotice.Describe(response.Headers) is { } found
                ? $"(廃止の告知 {found})"
                : "";
            throw new HttpRequestException(
                $"{location} が {(int)response.StatusCode} {response.ReasonPhrase} を返した{notice}",
                null,
                response.StatusCode
            );
        }

        if (response.Content.Headers.ContentLength > limit)
        {
            throw new InvalidDataException(
                $"{location} の本文の {response.Content.Headers.ContentLength} バイトが上限の {limit} バイトを超える"
            );
        }

        await using var stream = await response.Content.ReadAsStreamAsync(deadline);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, deadline)) > 0)
        {
            if (buffer.Length + read > limit)
            {
                throw new InvalidDataException(
                    $"{location} の本文の受信が上限の {limit} バイトを超える"
                );
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), deadline);
        }

        buffer.Position = 0;
        using var reader = new StreamReader(
            buffer,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true
        );
        return await reader.ReadToEndAsync(deadline);
    }
}
