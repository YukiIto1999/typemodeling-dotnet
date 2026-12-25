using System.Diagnostics;
using System.Text;

namespace TypeModeling.Corpus.Tests;

/// <summary>net11.0 の実行役の一つの process の起動から回収までの所有者</summary>
/// <remarks>
/// 起動と同時の標準エラー出力の継続の読み取りと末尾だけの保持
/// 停止の順: 標準入力の終わり・猶予の後の木の停止・終了とパイプの回収・Dispose
/// 一つの受け渡しの有限の上限
/// 利用者による排他の前提
/// </remarks>
internal sealed class Net11ProbeRunner
{
    /// <summary>標準入力の終わりから自らの終了までの猶予</summary>
    private static readonly TimeSpan ExitGrace = TimeSpan.FromSeconds(5);

    /// <summary>停止の後の回収の各段の待機の上限</summary>
    /// <remarks>混んだ機での回収の遅れを失敗にしない止まりの守り</remarks>
    private static readonly TimeSpan CollectLimit = TimeSpan.FromMinutes(5);

    /// <summary>保持する標準エラー出力の末尾の文字数</summary>
    private const int ErrorTailLength = 16 * 1024;

    /// <summary>動いている実行役の process</summary>
    private readonly Process _process;

    /// <summary>標準エラー出力の末尾の排他</summary>
    private readonly Lock _errorGate = new();

    /// <summary>標準エラー出力の末尾</summary>
    private readonly StringBuilder _errorTail = new();

    /// <summary>標準エラー出力の終端で完了する task</summary>
    private readonly TaskCompletionSource _errorClosed = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    /// <summary>末尾より前を捨てた標準エラー出力の有無</summary>
    private bool _errorTruncated;

    /// <summary>上限を超えても終わっていない最後の受け渡し</summary>
    private Task<string?>? _pending;

    /// <summary>起動した process の受け取りと標準エラー出力の読み取りの登録</summary>
    /// <param name="process">起動前の process</param>
    private Net11ProbeRunner(Process process)
    {
        _process = process;
        _process.ErrorDataReceived += (_, line) => KeepError(line.Data);
    }

    /// <summary>実行役の起動</summary>
    /// <param name="dotnet">dotnet の muxer</param>
    /// <param name="runner">実行役の assembly</param>
    /// <returns>標準エラー出力を読み始めた実行役</returns>
    /// <exception cref="InvalidOperationException">起動の失敗</exception>
    internal static Net11ProbeRunner Start(string dotnet, string runner)
    {
        var start = new ProcessStartInfo(dotnet)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.ASCII,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(runner);
        var owner = new Net11ProbeRunner(new Process { StartInfo = start });
        try
        {
            if (!owner._process.Start())
            {
                throw new InvalidOperationException("net11.0 の実行役を起こせない");
            }
        }
        catch
        {
            owner._process.Dispose();
            throw;
        }

        try
        {
            owner._process.BeginErrorReadLine();
        }
        catch (Exception exception)
        {
            var kill = owner.KillTree();
            owner._process.Dispose();
            if (kill is not null)
            {
                throw new AggregateException(exception, kill);
            }

            throw;
        }

        return owner;
    }

    /// <summary>一つの probe の受け渡しと戻り値の一行の受け取り</summary>
    /// <param name="request">probe と参照の path の一行</param>
    /// <param name="limit">受け渡しから戻り値までの上限</param>
    /// <param name="time">上限を計る時計</param>
    /// <returns>戻り値の base64 の一行か実行役が終わったときの null</returns>
    /// <exception cref="TimeoutException">上限までの戻り値の未着</exception>
    /// <remarks>上限の超過で残した受け渡しの停止での回収</remarks>
    internal async Task<string?> Exchange(string request, TimeSpan limit, TimeProvider time)
    {
        var exchange = ExchangeCore(request);
        _pending = exchange;
        return await exchange.WaitAsync(limit, time).ConfigureAwait(false);
    }

    /// <summary>実行役の停止と回収</summary>
    /// <returns>標準エラー出力の末尾</returns>
    /// <exception cref="AggregateException">停止と回収の段の失敗の全て</exception>
    internal async Task<string> Stop()
    {
        var failures = new List<Exception>();
        try
        {
            _process.StandardInput.Close();
        }
        catch (IOException)
        {
            // すでに終わった実行役の閉じた pipe
        }

        using (var grace = new CancellationTokenSource(ExitGrace))
        {
            await _process
                .WaitForExitAsync(grace.Token)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        if (!_process.HasExited && KillTree() is { } kill)
        {
            failures.Add(kill);
        }

        await Collect(_process.WaitForExitAsync(), "終了", failures).ConfigureAwait(false);
        if (_pending is { } pending)
        {
            await Collect(pending, "標準出力の読み取り", failures).ConfigureAwait(false);
        }

        await Collect(_errorClosed.Task, "標準エラー出力の読み取り", failures)
            .ConfigureAwait(false);
        _process.Dispose();
        return failures.Count == 0 ? ErrorTail() : throw new AggregateException(failures);
    }

    /// <summary>上限を与えた回収の待機と失敗の記録</summary>
    /// <param name="task">回収する task</param>
    /// <param name="stage">失敗の文言での段の名前</param>
    /// <param name="failures">失敗の記録先</param>
    /// <returns>待機の完了</returns>
    private static async Task Collect(Task task, string stage, List<Exception> failures)
    {
        await task.WaitAsync(CollectLimit).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!task.IsCompleted)
        {
            failures.Add(
                new TimeoutException(
                    $"net11.0 の実行役の{stage}が {CollectLimit} 以内に終わらなかった"
                )
            );
        }
        else if (task.Exception is { } exception)
        {
            failures.AddRange(exception.InnerExceptions);
        }
    }

    /// <summary>実行役とその子の停止</summary>
    /// <returns>止められなかった理由か止めたときの null</returns>
    private Exception? KillTree()
    {
        try
        {
            _process.Kill(entireProcessTree: true);
            return null;
        }
        catch (Exception exception)
            when (exception
                    is InvalidOperationException
                        or System.ComponentModel.Win32Exception
                        or AggregateException
            )
        {
            return exception;
        }
    }

    /// <summary>受け渡しの本体</summary>
    /// <param name="request">probe と参照の path の一行</param>
    /// <returns>戻り値の一行か実行役が終わったときの null</returns>
    private async Task<string?> ExchangeCore(string request)
    {
        try
        {
            await _process.StandardInput.WriteLineAsync(request).ConfigureAwait(false);
            await _process.StandardInput.FlushAsync().ConfigureAwait(false);
        }
        catch (IOException)
        {
            // 終わった実行役の閉じた pipe への書き込み
            return null;
        }

        return await _process.StandardOutput.ReadLineAsync().ConfigureAwait(false);
    }

    /// <summary>標準エラー出力の一行の末尾への追記</summary>
    /// <param name="line">読んだ一行か終端の null</param>
    private void KeepError(string? line)
    {
        if (line is null)
        {
            _errorClosed.TrySetResult();
            return;
        }

        lock (_errorGate)
        {
            _errorTail.Append(line).Append('\n');
            if (_errorTail.Length > ErrorTailLength)
            {
                _errorTail.Remove(0, _errorTail.Length - ErrorTailLength);
                _errorTruncated = true;
            }
        }
    }

    /// <summary>保持した標準エラー出力の末尾</summary>
    /// <returns>捨てた前の部分の印と末尾</returns>
    private string ErrorTail()
    {
        lock (_errorGate)
        {
            return (_errorTruncated ? "…" : "") + _errorTail;
        }
    }
}
