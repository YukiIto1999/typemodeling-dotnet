using System.Net;

namespace TypeModeling.Specification;

/// <summary>参照の文書の取得の相手と上限</summary>
/// <remarks>
/// 時間と大きさの既定値は外部への送信を伴う計測の無い停止のための上限
/// 一件の取得の全体の上限は速度の超過の待ちと転送の全てを含む値
/// </remarks>
public sealed record RefreshPolicy
{
    /// <summary>robots.txt の group を選ぶ名前(RFC 9309 の product token)
    /// User-Agent での名乗り</summary>
    public required string ProductToken { get; init; }

    /// <summary>User-Agent に添える運用者への連絡先</summary>
    public required string Contact { get; init; }

    /// <summary>取得を許す相手の origin(小文字の scheme と host と既定でないときの port)
    /// 例: https://api.github.com</summary>
    public required IReadOnlySet<string> AllowedOrigins { get; init; }

    /// <summary>名前解決の後の接続を許す address の判定
    /// 既定は公開の address だけの許可</summary>
    public Func<IPAddress, bool> AllowsAddress { get; init; } = PublicAddress.Is;

    /// <summary>時刻と待ちの源</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>接続の確立の上限</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>要求の送信から応答のヘッダーの受信までの上限</summary>
    public TimeSpan ResponseTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>一件の取得の全体(転送と速度の超過の待ちと本文の受信)の上限</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>接続の寿命の上限
    /// 作り直しのときの名前の解決し直し</summary>
    public TimeSpan PooledConnectionLifetime { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>使わない接続の保持の上限</summary>
    public TimeSpan PooledConnectionIdleTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>一件の取得の転送の上限の回数
    /// 既定は RFC 9309 §2.3.1.2 の robots.txt の転送の最低の 5 回</summary>
    public int MaxRedirects { get; init; } = 5;

    /// <summary>相手が Retry-After か残りの回数の復帰時刻で示した待ちのうち守る長さの上限
    /// 超える待ちでの取得の停止</summary>
    public TimeSpan MaxWait { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>速度の超過の応答の後の一件の要求の再送の上限の回数
    /// 超えたときの取得の停止</summary>
    public int MaxThrottleRetries { get; init; } = 2;

    /// <summary>文書の本文の受信の上限の byte 数</summary>
    public long DocumentMaxBytes { get; init; } = 16L * 1024 * 1024;

    /// <summary>robots.txt の本文の受信の上限の byte 数
    /// 既定は RFC 9309 §2.5 の読む量の下限の 500 KiB</summary>
    public long RobotsMaxBytes { get; init; } = 500L * 1024;
}
