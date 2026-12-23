using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace TypeModeling.Specification;

/// <summary>参照の文書の取得先の取り決めを守る HTTP の取得</summary>
/// <remarks>
/// 相手ごとの robots.txt を先に読んだ許された path だけの取得
/// User-Agent での product token と運用者への連絡先の名乗り
/// 自動の転送の不使用と上限付きの転送の一つずつへの相手の一覧と接続先と robots.txt の判定の適用
/// 名前解決の後の address の判定とその address への接続
/// 速度の超過の応答と残りの回数の 0 への期限内の待ちか停止
/// 接続と応答のヘッダーと一件の取得の全体の時間の上限
/// 文書と robots.txt ごとの受信の byte 数の上限
/// 廃止の告知と読まずに無視した JSON の項目の受信ごとの書き出し
/// 同時の呼び出しへの非対応(一件ずつの順の取得の前提)
/// </remarks>
public sealed partial class PoliteClient : IDisposable
{
    private readonly RefreshPolicy policy;
    private readonly TextWriter log;
    private readonly HttpClient http;
    private readonly Dictionary<string, RobotsRules> robots = new(StringComparer.Ordinal);
    private readonly HashSet<string> reported = new(StringComparer.Ordinal);
    private int notices;

    /// <summary>取得の相手と上限と書き出す先からの組み立て</summary>
    /// <param name="policy">取得の相手と上限</param>
    /// <param name="log">廃止の告知と未知の項目の受信ごとの書き出し先</param>
    public PoliteClient(RefreshPolicy policy, TextWriter log)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(log);
        this.policy = policy;
        this.log = log;
        http = new HttpClient(Handler()) { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"{policy.ProductToken} ({policy.Contact})");
    }

    /// <summary>廃止の告知を受けたときの 1 と受けなかったときの 0 の終了コード</summary>
    public int ExitCode => notices > 0 ? 1 : 0;

    /// <inheritdoc/>
    public void Dispose() => http.Dispose();

    /// <summary>一件の文書の取得</summary>
    /// <param name="location">取得する URL</param>
    /// <param name="accept">Accept のヘッダーの値
    /// 無いときの null</param>
    /// <returns>成功の応答の本文</returns>
    /// <exception cref="InvalidOperationException">相手の一覧か robots.txt か接続先が許さないときと速度の超過の待ちが上限を超えるときと届かないとき</exception>
    /// <exception cref="HttpRequestException">相手が成功でない応答を返したとき
    /// 廃止の告知の書き出しの後</exception>
    /// <exception cref="InvalidDataException">本文が受信の上限を超えるとき</exception>
    /// <exception cref="TimeoutException">接続か応答のヘッダーか取得の全体が上限の時間を超えるとき</exception>
    public async Task<string> Get(Uri location, string? accept = null)
    {
        ArgumentNullException.ThrowIfNull(location);
        using var deadline = new CancellationTokenSource(policy.RequestTimeout, policy.Clock);
        try
        {
            return await Document(location, accept, deadline.Token);
        }
        catch (OperationCanceledException exception) when (deadline.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"{location} の取得が全体の上限 {policy.RequestTimeout} の間に終わらない",
                exception
            );
        }
    }

    /// <summary>外部の JSON の object の重複した項目を拒んだ読み取りと known に無い最上位の項目の名前の受信ごとの書き出し</summary>
    /// <param name="location">取得する URL</param>
    /// <param name="accept">Accept のヘッダーの値
    /// 無いときの null</param>
    /// <param name="known">読み手が知っている最上位の項目の名前</param>
    /// <returns>最上位の値
    /// 未知の項目の名前と送り手の書き出しの後</returns>
    public async Task<JsonElement> GetJson(
        Uri location,
        string? accept,
        IReadOnlyCollection<string> known
    )
    {
        ArgumentNullException.ThrowIfNull(location);
        var (root, unknown) = ExternalJson.Read(await Get(location, accept), known);
        foreach (var name in unknown)
        {
            await Record(
                $"読まずに無視した未知の項目 {location.GetLeftPart(UriPartial.Path)}: {name}"
            );
        }

        return root;
    }

    /// <summary>応答の廃止の告知の受信の時点の書き出し</summary>
    private async Task Notice(Uri location, HttpResponseMessage response)
    {
        if (RetirementNotice.Describe(response.Headers) is { } notice)
        {
            notices++;
            await Record($"廃止の告知 {location.GetLeftPart(UriPartial.Path)}: {notice}");
        }
    }

    /// <summary>初出の行だけの書き出し</summary>
    private async Task Record(string line)
    {
        if (reported.Add(line))
        {
            await log.WriteLineAsync($"refresh-references: {line}");
            await log.FlushAsync();
        }
    }

    /// <summary>自動の転送と proxy と cookie と自動の展開を使わない接続の設定
    /// 相手ごとの接続の数の 1 への制限</summary>
    private SocketsHttpHandler Handler() =>
        new()
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
            MaxConnectionsPerServer = 1,
            ConnectTimeout = policy.ConnectTimeout,
            PooledConnectionLifetime = policy.PooledConnectionLifetime,
            PooledConnectionIdleTimeout = policy.PooledConnectionIdleTimeout,
            ConnectCallback = Connect,
        };

    /// <summary>名前の解決と全ての address の判定と判定した address への接続
    /// 一つでも許さない address があるときの接続の拒否</summary>
    private async ValueTask<Stream> Connect(
        SocketsHttpConnectionContext context,
        CancellationToken cancellation
    )
    {
        var host = context.DnsEndPoint.Host;
        var addresses = await Dns.GetHostAddressesAsync(host, cancellation);
        if (addresses.Length == 0 || !addresses.All(policy.AllowsAddress))
        {
            throw new InvalidOperationException(
                $"{host} の名前解決の結果 [{string.Join(", ", addresses.Select(address => address.ToString()))}] に接続を許さない address がある"
            );
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellation);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
