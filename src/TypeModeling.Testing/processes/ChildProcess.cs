using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace TypeModeling.Testing.Processes;

/// <summary>子の process の起動とどの終了の経路でも木を止めて回収する所有者</summary>
/// <remarks>
/// 起動した子の経路: 正常の終了・時間切れ・呼び出し元の取り消し・出力の読み取りの失敗
/// どの経路でも終了と標準出力と標準エラー出力の読み取りの完了を待ってからの返却
/// 途中で止める経路での子が起こした孫も含めた process の木の停止
/// </remarks>
internal static class ChildProcess
{
    /// <summary>Unix で .NET が signal で止まった子の終了 code を表すときに足す値</summary>
    /// <remarks>
    /// .NET が返す signal による終了は 128 と signal 番号の和の終了 code
    /// WIFSIGNALED を別に返さない .NET
    /// </remarks>
    private const int SignalExitCodeBase = 128;

    /// <summary>Linux の signal 番号の上限(実時間 signal を含む範囲)</summary>
    private const int MaxSignal = 64;

    /// <summary>起動した dotnet と git を待つ上限(30 分)</summary>
    /// <remarks>
    /// 子の時間は solution の大きさと機の負荷で変わる量
    /// この上限は止まった子を止める守り
    /// 性能の予算ではない上限
    /// 実際の期限の持ち手は呼び出し側の CancellationToken
    /// </remarks>
    internal const int HangTimeoutMilliseconds = 1_800_000;

    /// <summary>実際の時計で上限を計る子の process の実行</summary>
    /// <param name="startInfo">起動する実行ファイルと引数</param>
    /// <param name="timeoutMilliseconds">子が終わるまで待つ有限の上限</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>終了 code で終わった子の終了 code と出力の非同期取得</returns>
    internal static Task<ChildProcessResult> RunAsync(
        ProcessStartInfo startInfo,
        int timeoutMilliseconds,
        CancellationToken cancellationToken
    ) => RunAsync(startInfo, timeoutMilliseconds, TimeProvider.System, cancellationToken);

    /// <summary>子の process の実行</summary>
    /// <param name="startInfo">
    /// 起動する実行ファイルと引数
    /// 標準出力と標準エラー出力はこの型が pipe で受ける出力
    /// </param>
    /// <param name="timeoutMilliseconds">子が終わるまで待つ有限の上限</param>
    /// <param name="time">上限を計る時計</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>終了 code で終わった子の終了 code と出力の非同期取得</returns>
    /// <exception cref="OperationCanceledException">
    /// 呼び出し元の取り消し
    /// 起動の前なら子を起動しない作り
    /// </exception>
    /// <exception cref="TimeoutException">上限までの子の未終了</exception>
    /// <exception cref="InvalidOperationException">signal による子の停止</exception>
    /// <exception cref="AggregateException">
    /// 停止の経路での終了の待機と読み取りと木の停止のうち二つ以上の失敗
    /// 全ての失敗の保持
    /// </exception>
    /// <remarks>
    /// 終了の判定は一度だけ
    /// 同時に成り立つ取り消しや時間切れより先の読み取りの失敗の返却
    /// 取り消しと時間切れがともに成り立つときの取り消しとしての返却
    /// 理由: 結果を待つ者の不在
    /// </remarks>
    internal static async Task<ChildProcessResult> RunAsync(
        ProcessStartInfo startInfo,
        int timeoutMilliseconds,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.UseShellExecute = false;

        cancellationToken.ThrowIfCancellationRequested();
        using var process = new Process { StartInfo = startInfo };
        process.Start();
        var exit = process.WaitForExitAsync(CancellationToken.None);
        var standardOutput = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var standardError = process.StandardError.ReadToEndAsync(CancellationToken.None);

        using var timeoutSource = new CancellationTokenSource(
            TimeSpan.FromMilliseconds(timeoutMilliseconds),
            time
        );
        using var stopSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutSource.Token
        );
        var stopRequested = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        using (stopSource.Token.Register(() => stopRequested.TrySetResult()))
        {
            if (
                !await RanToEndAsync([exit, standardOutput, standardError], stopRequested.Task)
                    .ConfigureAwait(false)
            )
            {
                await StopAsync(process, exit, standardOutput, standardError).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException(
                    $"{Display(startInfo)} が {timeoutMilliseconds}ms 以内に終了しなかった"
                );
            }
        }

        var output = await standardOutput.ConfigureAwait(false);
        var error = await standardError.ConfigureAwait(false);
        if (Signaled(startInfo, process.ExitCode, output, error) is { } signaled)
            throw signaled;

        return new ChildProcessResult(process.ExitCode, output, error);
    }

    /// <summary>子の終了と読み取りの全ての完了か最初の失敗か停止の要求までの待機</summary>
    /// <param name="children">子の終了と標準出力と標準エラー出力の読み取り</param>
    /// <param name="stopRequested">取り消しか時間切れで完了する task</param>
    /// <returns>
    /// 全てが成功で完了した場合の true
    /// 失敗か停止の要求で待機をやめた場合の false
    /// </returns>
    private static async Task<bool> RanToEndAsync(Task[] children, Task stopRequested)
    {
        var pending = children.ToList();
        while (pending.Count > 0)
        {
            var completed = await Task.WhenAny([.. pending, stopRequested]).ConfigureAwait(false);
            if (completed == stopRequested || !completed.IsCompletedSuccessfully)
                return false;
            pending.Remove(completed);
        }

        return true;
    }

    /// <summary>process の木の停止と子の終了と読み取りの回収</summary>
    /// <param name="process">止める子の process</param>
    /// <param name="exit">子の終了の待機</param>
    /// <param name="standardOutput">標準出力の読み取り</param>
    /// <param name="standardError">標準エラー出力の読み取り</param>
    /// <returns>子の終了と読み取りの終わりの時点で完了する task</returns>
    /// <exception cref="AggregateException">終了の待機と読み取りと木の停止のうち二つ以上の失敗</exception>
    /// <remarks>
    /// 子が起こした MSBuild の node などの孫の停止
    /// 止めた子を回収せずに残さない作り
    /// 木の停止による pipe の書き手の閉じと読み取りの終端での終わり
    /// 終了の待機の失敗でも飛ばさない読み取りの回収
    /// 取り消しや時間切れに置き換えない一つだけの失敗のそのままの送出
    /// 木の一部を止められなかったときも子の終了の待機
    /// 二つ以上の失敗の全ての送出
    /// </remarks>
    private static async Task StopAsync(
        Process process,
        Task exit,
        Task<string> standardOutput,
        Task<string> standardError
    )
    {
        var stopFailure = KillTree(process);
        var children = Task.WhenAll(exit, standardOutput, standardError);
        await children.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        var failures = new List<Exception>(
            children.Exception?.InnerExceptions ?? Enumerable.Empty<Exception>()
        );
        if (stopFailure is not null)
            failures.Add(stopFailure);

        if (failures.Count > 1)
            throw new AggregateException(failures);
        if (stopFailure is not null)
            throw new InvalidOperationException("子の process の木を止められなかった", stopFailure);
        if (failures.Count == 1)
            ExceptionDispatchInfo.Throw(failures[0]);
    }

    /// <summary>process の木の停止</summary>
    /// <param name="process">止める子の process</param>
    /// <returns>
    /// 木の一部を止められなかった理由
    /// 全て止めたか子がすでに終わっていた場合は null
    /// </returns>
    private static Exception? KillTree(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            return null;
        }
        catch (Exception exception) when (exception is AggregateException or Win32Exception)
        {
            return exception;
        }
    }

    /// <summary>signal で止められた子の失敗</summary>
    /// <param name="startInfo">起動した実行ファイルと引数</param>
    /// <param name="exitCode">.NET が返した終了 code</param>
    /// <param name="standardOutput">子の標準出力</param>
    /// <param name="standardError">子の標準エラー出力</param>
    /// <returns>
    /// signal で止まった場合はその番号と出力を載せた失敗
    /// 終了 code で終わった場合は null
    /// </returns>
    private static InvalidOperationException? Signaled(
        ProcessStartInfo startInfo,
        int exitCode,
        string standardOutput,
        string standardError
    ) =>
        Signal(exitCode) is { } signal
            ? new InvalidOperationException(
                $"{Display(startInfo)} が signal {signal} で止められた。\n{standardOutput}\n{standardError}"
            )
            : null;

    /// <summary>終了 code からの子を止めた signal の番号の読み取り</summary>
    /// <param name="exitCode">.NET が返した終了 code</param>
    /// <returns>
    /// signal で止まった場合はその番号
    /// 終了 code で終わった場合は null
    /// </returns>
    /// <remarks>
    /// Unix の .NET が返す signal で止まった子の値は 128 と signal 番号の和
    /// 129 以上の終了 code で自ら終わる子との区別の不能
    /// 起動する dotnet と git が使わないこの範囲の終了 code
    /// (git の 129 は使い方の誤りでこの型の呼び出し元が渡す固定の引数では起きない値)
    /// </remarks>
    private static int? Signal(int exitCode) =>
        !OperatingSystem.IsWindows()
        && exitCode is > SignalExitCodeBase and <= SignalExitCodeBase + MaxSignal
            ? exitCode - SignalExitCodeBase
            : null;

    /// <summary>message に載せる起動の表示</summary>
    /// <param name="startInfo">起動した実行ファイルと引数</param>
    /// <returns>実行ファイルの名前と引数を空白で区切った文字列</returns>
    private static string Display(ProcessStartInfo startInfo) =>
        string.Join(
            ' ',
            [Path.GetFileNameWithoutExtension(startInfo.FileName), .. startInfo.ArgumentList]
        );
}
