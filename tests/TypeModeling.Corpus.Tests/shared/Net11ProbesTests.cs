using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Corpus.Tests;

/// <summary>net11.0 の実行役の止まり方と回収の故障の注入による検証</summary>
public sealed class Net11ProbesTests
{
    /// <summary>一つの検査の完了を待つ上限</summary>
    private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(90);

    /// <summary>
    /// 標準エラー出力を pipe の容量より多く書く probe の戻り値の受け取り
    /// 故障の注入: 4 MiB の標準エラー出力
    /// </summary>
    /// <returns>標準エラー出力の継続の読み取りの検証の完了</returns>
    [Test]
    public async Task A_probe_that_floods_standard_error_still_returns()
    {
        var probe = Compile(
            """
            var line = new string('x', 4096);
            for (var index = 0; index < 1024; index++) System.Console.Error.WriteLine(line);
            return "flooded";
            """
        );

        await Assert
            .That(await Net11Probes.Run(probe, null, null).WaitAsync(StepTimeout))
            .IsEqualTo("flooded");
    }

    /// <summary>
    /// 上限までに答えない probe の実行役の停止と理由の返却と次の probe での起こし直し
    /// 故障の注入: 戻らない probe
    /// </summary>
    /// <returns>上限の超過の検証の完了</returns>
    /// <remarks>probe が動き始めた後の上限の到来</remarks>
    [Test]
    public async Task A_probe_that_does_not_return_in_time_stops_the_runner_and_the_next_probe_runs()
    {
        var directory = Directory.CreateTempSubdirectory("typemodeling-hanging-probe-").FullName;
        try
        {
            var started = Path.Combine(directory, "started");
            var hanging = Compile(
                $"""
                System.Console.Error.WriteLine("hanging-probe");
                System.IO.File.WriteAllText({SymbolDisplay.FormatLiteral(
                    started,
                    quote: true
                )}, "");
                System.Threading.Thread.Sleep(System.Threading.Timeout.Infinite);
                return "";
                """
            );

            var reason = await Net11Probes
                .Run(hanging, null, null, TimeSpan.FromSeconds(2), new TimeAfterFile(started))
                .WaitAsync(StepTimeout);

            await Assert.That(reason).Contains("以内に答えなかった");
            await Assert.That(reason).Contains("hanging-probe");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }

        await Assert
            .That(
                await Net11Probes
                    .Run(Compile("return \"next\";"), null, null)
                    .WaitAsync(StepTimeout)
            )
            .IsEqualTo("next");
    }

    /// <summary>
    /// 実行役を終わらせる probe の標準エラー出力つきの理由と次の probe での起こし直し
    /// 故障の注入: process を終わらせる probe
    /// </summary>
    /// <returns>実行役の終了の検証の完了</returns>
    [Test]
    public async Task A_probe_that_ends_the_runner_reports_its_standard_error_and_the_next_probe_runs()
    {
        var exiting = Compile(
            """
            System.Console.Error.WriteLine("exiting-probe");
            System.Environment.Exit(3);
            return "";
            """
        );

        var reason = await Net11Probes.Run(exiting, null, null).WaitAsync(StepTimeout);

        await Assert.That(reason).Contains("実行役が終わった");
        await Assert.That(reason).Contains("exiting-probe");
        await Assert
            .That(
                await Net11Probes
                    .Run(Compile("return \"next\";"), null, null)
                    .WaitAsync(StepTimeout)
            )
            .IsEqualTo("next");
    }

    /// <summary>Probe.Run() の本体からの net11.0 の probe の image</summary>
    /// <param name="body">string を返す Probe.Run() の本体</param>
    /// <returns>probe の image</returns>
    private static byte[] Compile(string body)
    {
        var compilation = CSharpCompilation.Create(
            $"probe-{Guid.NewGuid():N}",
            [
                CSharpSyntaxTree.ParseText(
                    $"public static class Probe {{ public static string Run() {{ {body} }} }}"
                ),
            ],
            Basic.Reference.Assemblies.Net110.References.All,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        return emitted.Success
            ? image.ToArray()
            : throw new InvalidOperationException(string.Join("\n", emitted.Diagnostics));
    }

    /// <summary>file の出現を上限の到来とする時計</summary>
    /// <param name="path">出現を待つ file</param>
    /// <remarks>理由: 実行役の起動の遅れに依らない probe が動き始めた後の時間切れ</remarks>
    private sealed class TimeAfterFile(string path) : TimeProvider
    {
        /// <summary>file の出現を確かめる間隔</summary>
        private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);

        /// <inheritdoc/>
        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period
        ) =>
            base.CreateTimer(
                _ =>
                {
                    if (File.Exists(path))
                    {
                        callback(state);
                    }
                },
                null,
                Interval,
                Interval
            );
    }
}
