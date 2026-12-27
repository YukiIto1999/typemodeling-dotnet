using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace TypeModeling.Specification.Tests;

/// <summary>取得の試験の相手の 127.0.0.1 の HTTP/1.1 の server</summary>
/// <remarks>
/// 一つの接続での一つの要求への応答と接続の切断
/// 受けた要求の path と query と時刻の記録
/// 外部への送信の無い取得の試験の相手
/// </remarks>
internal sealed class FakePeer : IAsyncDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly Func<string, int, Reply> respond;
    private readonly CancellationTokenSource stop = new();
    private readonly ConcurrentQueue<(string Path, DateTimeOffset At)> requests = new();
    private readonly Task serving;

    /// <summary>応答の決め方からの起動</summary>
    /// <param name="respond">要求の path と query とその path への何回目かの要求(0 から)からの応答</param>
    public FakePeer(Func<string, int, Reply> respond)
    {
        this.respond = respond;
        listener.Start();
        serving = Serve();
    }

    /// <summary>この相手の origin</summary>
    public string Origin => $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";

    /// <summary>受けた要求の path と query の受けた順の並び</summary>
    public IReadOnlyList<string> Paths => [.. requests.Select(request => request.Path)];

    /// <summary>path と query への要求を受けた時刻の受けた順の並び</summary>
    /// <param name="path">path と query</param>
    /// <returns>受けた時刻</returns>
    public IReadOnlyList<DateTimeOffset> Times(string path) =>
        [.. requests.Where(request => request.Path == path).Select(request => request.At)];

    /// <summary>この相手の path と query の URL</summary>
    /// <param name="path">/ で始まる path と query</param>
    /// <returns>URL</returns>
    public Uri At(string path) => new($"{Origin}{path}");

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync();
        listener.Stop();
        await serving;
        stop.Dispose();
    }

    private async Task Serve()
    {
        var handlers = new List<Task>();
        while (!stop.IsCancellationRequested)
        {
            try
            {
                handlers.Add(Handle(await listener.AcceptTcpClientAsync(stop.Token)));
            }
            catch (Exception exception)
                when (exception
                        is OperationCanceledException
                            or SocketException
                            or ObjectDisposedException
                )
            {
                break;
            }
        }

        await Task.WhenAll(handlers);
    }

    private async Task Handle(TcpClient client)
    {
        using (client)
        {
            var stream = client.GetStream();
            try
            {
                using var reader = new StreamReader(
                    stream,
                    Encoding.ASCII,
                    false,
                    1024,
                    leaveOpen: true
                );
                // 要求を送らずに閉じた接続の読み飛ばし
                if (await reader.ReadLineAsync(stop.Token) is not { Length: > 0 } line)
                    return;

                while (!string.IsNullOrEmpty(await reader.ReadLineAsync(stop.Token)))
                {
                    // ヘッダーの読み飛ばし
                }

                var path = line.Split(' ')[1];
                var count = requests.Count(request => request.Path == path);
                requests.Enqueue((path, DateTimeOffset.UtcNow));
                await respond(path, count).Write(stream, stop.Token);
            }
            catch (Exception exception)
                when (exception
                        is IOException
                            or OperationCanceledException
                            or ObjectDisposedException
                )
            {
                // 相手の切断と停止での打ち切り
            }
        }
    }
}

/// <summary>試験の相手の一つの応答</summary>
/// <param name="Status">状態の番号</param>
/// <param name="Headers">応答のヘッダー</param>
/// <param name="Body">本文</param>
/// <param name="Kind">応答の送り方</param>
internal sealed record Reply(
    int Status,
    IReadOnlyList<(string Name, string Value)> Headers,
    string Body,
    ReplyKind Kind = ReplyKind.Complete
)
{
    /// <summary>Content-Length の付いた本文の応答</summary>
    /// <param name="status">状態の番号</param>
    /// <param name="body">本文</param>
    /// <param name="headers">ヘッダー</param>
    /// <returns>応答</returns>
    public static Reply Of(
        int status,
        string body = "",
        params (string Name, string Value)[] headers
    ) => new(status, headers, body);

    /// <summary>転送の応答</summary>
    /// <param name="status">状態の番号</param>
    /// <param name="location">転送先</param>
    /// <returns>応答</returns>
    public static Reply Redirect(int status, string location) =>
        Of(status, "", ("Location", location));

    /// <summary>応答を返さない相手</summary>
    public static Reply Stall { get; } = new(0, [], "", ReplyKind.Stall);

    /// <summary>Content-Length の無い本文を接続の終わりまで送り続ける応答</summary>
    /// <param name="bytes">送る byte 数</param>
    /// <returns>応答</returns>
    public static Reply Endless(int bytes) =>
        new(200, [], new string('a', bytes), ReplyKind.UntilClose);

    /// <summary>接続への書き込み</summary>
    /// <param name="stream">接続</param>
    /// <param name="cancellation">停止</param>
    /// <returns>書き込みの完了</returns>
    public async Task Write(Stream stream, CancellationToken cancellation)
    {
        if (Kind == ReplyKind.Stall)
        {
            await Task.Delay(Timeout.Infinite, cancellation);
            return;
        }

        var body = Encoding.UTF8.GetBytes(Body);
        var head = new StringBuilder(
            $"HTTP/1.1 {Status} {(HttpStatusCode)Status}\r\nConnection: close\r\n"
        );
        foreach (var (name, value) in Headers)
        {
            head.Append(CultureInfo.InvariantCulture, $"{name}: {value}\r\n");
        }

        if (Kind == ReplyKind.Complete)
        {
            head.Append(CultureInfo.InvariantCulture, $"Content-Length: {body.Length}\r\n");
        }

        await stream.WriteAsync(
            Encoding.ASCII.GetBytes(head.Append("\r\n").ToString()),
            cancellation
        );
        for (var offset = 0; offset < body.Length; offset += 4096)
        {
            await stream.WriteAsync(
                body.AsMemory(offset, Math.Min(4096, body.Length - offset)),
                cancellation
            );
        }
    }
}

/// <summary>試験の相手の応答の送り方</summary>
internal enum ReplyKind
{
    /// <summary>Content-Length の付いた本文</summary>
    Complete,

    /// <summary>Content-Length の無い接続の終わりまでの本文</summary>
    UntilClose,

    /// <summary>応答の無い待ち</summary>
    Stall,
}
