using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Processes;

namespace TypeModeling.Testing.Tests.Processes;

/// <summary>子の process の停止の経路での失敗の全件の伝達の実 process 検証</summary>
[UnsupportedOSPlatform("windows")]
public sealed class ChildProcessTests
{
    /// <summary>子の実行の完了を待つ上限</summary>
    private static readonly TimeSpan StepTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// 標準出力と標準エラー出力の両方の読み取りの失敗の両方の伝達
    /// 故障の注入: 不正な UTF-8 で必ず失敗する復号と両方の pipe への 0xFF の書き込み
    /// </summary>
    /// <returns>両方の読み取りの失敗の検証の完了</returns>
    [Test]
    public async Task Both_read_failures_reach_the_caller()
    {
        // PATH に依らない組み込みだけで回り続ける子
        // 読み取りの失敗による停止の経路の通過
        var start = new ProcessStartInfo("/bin/sh")
        {
            ArgumentList = { "-c", "printf '\\377'; printf '\\377' >&2; while :; do :; done" },
            StandardOutputEncoding = new UTF8Encoding(false, throwOnInvalidBytes: true),
            StandardErrorEncoding = new UTF8Encoding(false, throwOnInvalidBytes: true),
        };

        var failure = await Assert
            .That(async () =>
                await ChildProcess
                    .RunAsync(start, ChildProcess.HangTimeoutMilliseconds, CancellationToken.None)
                    .WaitAsync(StepTimeout)
            )
            .ThrowsExactly<AggregateException>();

        await Assert.That(failure!.InnerExceptions.Count).IsEqualTo(2);
        await Assert
            .That(failure.InnerExceptions.All(inner => inner is DecoderFallbackException))
            .IsTrue();
    }

    /// <summary>一つだけの読み取りの失敗の包まないそのままの伝達</summary>
    /// <returns>一つの読み取りの失敗の検証の完了</returns>
    [Test]
    public async Task A_single_read_failure_reaches_the_caller_unwrapped()
    {
        var start = new ProcessStartInfo("/bin/sh")
        {
            ArgumentList = { "-c", "printf '\\377'; while :; do :; done" },
            StandardOutputEncoding = new UTF8Encoding(false, throwOnInvalidBytes: true),
        };

        await Assert
            .That(async () =>
                await ChildProcess
                    .RunAsync(start, ChildProcess.HangTimeoutMilliseconds, CancellationToken.None)
                    .WaitAsync(StepTimeout)
            )
            .ThrowsExactly<DecoderFallbackException>();
    }
}
