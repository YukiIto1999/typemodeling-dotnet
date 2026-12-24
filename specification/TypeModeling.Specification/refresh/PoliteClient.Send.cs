using System.Globalization;
using System.Net;

namespace TypeModeling.Specification;

/// <summary>一件の要求の送信と相手の速度の意思への従い</summary>
/// <remarks>
/// 再試行の持ち主はこの一か所だけ(速度の超過の応答の後の再送)
/// 速度の超過の応答: 429 と残りの回数が 0 の 403(GitHub の REST API の速度の上限の超過)
/// 待ちの長さ: Retry-After(秒か HTTP 日時)か残りの回数の復帰時刻
/// 待ちの指定が無いときと待ちが上限を超えるときと再送が上限を超えるときの停止
/// 残りの回数(x-ratelimit-remaining)と復帰時刻(x-ratelimit-reset)の相手ごとの共有
/// 残りの回数が 0 の相手への復帰時刻までの次の送信の保留か停止
/// </remarks>
public sealed partial class PoliteClient
{
    private const string RemainingHeader = "x-ratelimit-remaining";
    private const string ResetHeader = "x-ratelimit-reset";

    // 残りの回数が 0 の相手の origin と復帰時刻
    private readonly Dictionary<string, DateTimeOffset> exhausted = new(StringComparer.Ordinal);

    private async Task<HttpResponseMessage> Send(
        Uri location,
        string? accept,
        CancellationToken deadline
    )
    {
        var origin = location.GetLeftPart(UriPartial.Authority);
        var retries = 0;
        while (true)
        {
            await AwaitQuota(origin, deadline);
            var response = await SendOnce(location, accept, deadline);
            RecordQuota(origin, response);
            if (Throttled(origin, response) is not { } wait)
            {
                return response;
            }

            var status = (int)response.StatusCode;
            response.Dispose();
            if (retries >= policy.MaxThrottleRetries || wait > policy.MaxWait)
            {
                throw new InvalidOperationException(
                    $"{location} が速度の超過の {status} を返し、求めた待ち {Describe(wait)} か再送の回数 {retries + 1} が上限(待ち {policy.MaxWait}、{policy.MaxThrottleRetries} 回)を超える"
                );
            }

            await Task.Delay(wait, policy.Clock, deadline);
            retries++;
        }
    }

    /// <summary>残りの回数が 0 の相手への復帰時刻までの保留
    /// 復帰までの待ちが上限を超えるときの停止</summary>
    private async Task AwaitQuota(string origin, CancellationToken deadline)
    {
        if (!exhausted.TryGetValue(origin, out var reset))
        {
            return;
        }

        var wait = reset - policy.Clock.GetUtcNow();
        if (wait > policy.MaxWait)
        {
            throw new InvalidOperationException(
                $"{origin} の残りの回数が 0 で復帰時刻 {reset:O} までの待ちが上限の {policy.MaxWait} を超える"
            );
        }

        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, policy.Clock, deadline);
        }

        exhausted.Remove(origin);
    }

    private void RecordQuota(string origin, HttpResponseMessage response)
    {
        if (Header(response, RemainingHeader) is not { } remaining)
        {
            return;
        }

        if (remaining == 0 && Header(response, ResetHeader) is { } reset)
        {
            exhausted[origin] = DateTimeOffset.FromUnixTimeSeconds(reset);
        }
        else if (remaining > 0)
        {
            exhausted.Remove(origin);
        }
    }

    /// <summary>速度の超過の応答の求める待ち
    /// 速度の超過でない応答での null と待ちの指定が無いときの TimeSpan.MaxValue</summary>
    private TimeSpan? Throttled(string origin, HttpResponseMessage response)
    {
        var limited =
            response.StatusCode == HttpStatusCode.TooManyRequests
            || (
                response.StatusCode == HttpStatusCode.Forbidden
                && Header(response, RemainingHeader) == 0
            );
        if (!limited)
        {
            return null;
        }

        var now = policy.Clock.GetUtcNow();
        TimeSpan? requested = null;
        if (response.Headers.RetryAfter is { } retryAfter)
        {
            requested = retryAfter.Delta ?? retryAfter.Date - now;
        }
        else if (exhausted.TryGetValue(origin, out var reset))
        {
            requested = reset - now;
        }

        return requested switch
        {
            null => TimeSpan.MaxValue,
            { } wait when wait < TimeSpan.Zero => TimeSpan.Zero,
            { } wait => wait,
        };
    }

    private static long? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values)
        && long.TryParse(
            values.LastOrDefault(),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var value
        )
            ? value
            : null;

    private static string Describe(TimeSpan wait) =>
        wait == TimeSpan.MaxValue ? "(指定無し)" : wait.ToString();

    /// <summary>一度の送信とヘッダーまでの受信と廃止の告知の書き出し</summary>
    /// <remarks>
    /// 応答のヘッダーの上限の超過と接続の確立の上限の超過の時間切れとしての区別
    /// 届かない相手(接続先の判定の拒否を含む)での何も取得しない停止
    /// </remarks>
    private async Task<HttpResponseMessage> SendOnce(
        Uri location,
        string? accept,
        CancellationToken deadline
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, location);
        if (accept is not null)
        {
            request.Headers.Accept.ParseAdd(accept);
        }

        using var headers = CancellationTokenSource.CreateLinkedTokenSource(deadline);
        headers.CancelAfter(policy.ResponseTimeout);
        try
        {
            var response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                headers.Token
            );
            await Notice(location, response);
            return response;
        }
        catch (OperationCanceledException exception)
            when (!deadline.IsCancellationRequested && headers.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"{location} の応答のヘッダーが上限の {policy.ResponseTimeout} の間に届かない",
                exception
            );
        }
        catch (Exception exception)
            when (!deadline.IsCancellationRequested
                && exception is OperationCanceledException or HttpRequestException
                && exception.InnerException is TimeoutException
            )
        {
            throw new TimeoutException(
                $"{location} への接続の確立が上限の {policy.ConnectTimeout} の間に終わらない",
                exception
            );
        }
        catch (HttpRequestException exception)
        {
            throw new InvalidOperationException($"{location} に届かない", exception);
        }
    }
}
