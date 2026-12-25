using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Corpus.Tests;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>loader が起動する dotnet host の選び方とその process の止め方の実 process 検証</summary>
/// <remarks>process の環境変数を書き換えるための他のテストとの並行の禁止</remarks>
[NotInParallel]
public sealed class SolutionClosureDotnetHostTests
{
    /// <summary>host の process が起動を知らせるまで待つ上限</summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(5);

    /// <summary>kill した process が消えるまで待つ上限</summary>
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromMinutes(5);

    /// <summary>DOTNET_HOST_PATH も PATH も host を示さないときの実行中の runtime の横にある host の使用</summary>
    /// <returns>host の解決の検証の完了</returns>
    [Test]
    public async Task The_host_beside_the_running_runtime_is_used_when_no_variable_names_one()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShapeWithUnevaluableTypes();
        using var hostPath = new EnvironmentVariableOverride("DOTNET_HOST_PATH", null);
        using var path = new EnvironmentVariableOverride("PATH", null);

        await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
            )
            .ThrowsExactly<InvalidOperationException>()
            .WithMessageContaining("MSB4019");
    }

    /// <summary>呼び出し元の取り消しでの DOTNET_HOST_PATH の host とその子の停止と取り消しとしての到達</summary>
    /// <returns>取り消しの検証の完了</returns>
    [Test]
    [UnsupportedOSPlatform("windows")]
    public async Task Caller_cancellation_kills_the_host_process_tree()
    {
        using var fixture = new TemporarySolutionFixture();
        using var host = new FakeHost();
        using var cancellation = new CancellationTokenSource();

        var load = host.Run(() =>
            SolutionClosureLoader.LoadAsync(Scan(fixture), cancellation.Token)
        );
        var (hostId, childId) = await host.StartedAsync(load);
        await cancellation.CancelAsync();

        await Assert.That(async () => await load).Throws<OperationCanceledException>();
        await Assert.That(await ExitedAsync(hostId)).IsTrue();
        await Assert.That(await ExitedAsync(childId)).IsTrue();
    }

    /// <summary>時間内に終わらない MSBuild の評価での host の停止と時間切れとしての到達</summary>
    /// <returns>時間切れの検証の完了</returns>
    [Test]
    [UnsupportedOSPlatform("windows")]
    public async Task An_evaluation_that_outlives_its_timeout_kills_the_host_and_times_out()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShape();
        using var host = new FakeHost();

        var evaluation = host.Run(() =>
            ClosureMsBuildQuery.PropertiesAsync(
                fixture.RepoRoot,
                "generated/types/Contract.Types.csproj",
                "Debug",
                ["TypeModelingProjectPath"],
                new TimeAfterFile(host.StartedFile),
                CancellationToken.None
            )
        );
        var (hostId, _) = await host.StartedAsync(evaluation);

        await Assert
            .That(async () => await evaluation)
            .ThrowsExactly<TimeoutException>()
            .WithMessage(
                "dotnet msbuild generated/types/Contract.Types.csproj -property:Configuration=Debug "
                    + "-getProperty:MSBuildProjectName -getProperty:TypeModelingProjectPath "
                    + "が 1800000ms 以内に終了しなかった"
            );
        await Assert.That(await ExitedAsync(hostId)).IsTrue();
    }

    /// <summary>process の消滅か親に回収されるのを待つ zombie 化の待機</summary>
    /// <param name="processId">待つ process の ID</param>
    /// <returns>上限までに消えた場合に true</returns>
    private static async Task<bool> ExitedAsync(int processId)
    {
        var deadline = DateTime.UtcNow + ExitTimeout;
        while (DateTime.UtcNow < deadline)
        {
            var stat = Path.Combine(
                "/proc",
                processId.ToString(CultureInfo.InvariantCulture),
                "stat"
            );
            if (!File.Exists(stat))
                return true;
            try
            {
                var content = await File.ReadAllTextAsync(stat);
                if (content[(content.LastIndexOf(')') + 2)..].StartsWith('Z'))
                    return true;
            }
            catch (IOException)
            {
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }

    /// <summary>fixture の solution を走査する設定</summary>
    /// <param name="fixture">走査する fixture</param>
    /// <returns>除外のない走査の設定</returns>
    private static SolutionClosureScan Scan(TemporarySolutionFixture fixture) =>
        new(
            fixture.RepoRoot,
            fixture.SolutionFileName,
            "Debug",
            new Dictionary<string, string>(StringComparer.Ordinal)
        );

    /// <summary>DOTNET_HOST_PATH に置く子を 1 つ起こして待ち続ける偽の dotnet host</summary>
    [UnsupportedOSPlatform("windows")]
    private sealed class FakeHost : IDisposable
    {
        private readonly string _directory = Directory
            .CreateTempSubdirectory("typemodeling-fake-dotnet-")
            .FullName;

        private EnvironmentVariableOverride? _hostPath;

        private int? _childId;

        /// <summary>host と子の起動の後に host が置く file</summary>
        internal string StartedFile => Path.Combine(_directory, "host.pid");

        /// <summary>偽の host を DOTNET_HOST_PATH に置いた処理の開始</summary>
        /// <typeparam name="T">処理の結果の型</typeparam>
        /// <param name="load">host を起動する処理の開始</param>
        /// <returns>処理の非同期完了</returns>
        internal Task<T> Run<T>(Func<Task<T>> load)
        {
            var script = Path.Combine(_directory, "dotnet");
            File.WriteAllText(
                script,
                $"""
                #!/bin/sh
                sleep 600 &
                echo $! > "{_directory}/child.pid"
                echo $$ > "{_directory}/host.pid.tmp"
                mv "{_directory}/host.pid.tmp" "{_directory}/host.pid"
                wait
                """
            );
            File.SetUnixFileMode(
                script,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            );
            _hostPath = new EnvironmentVariableOverride("DOTNET_HOST_PATH", script);
            return load();
        }

        /// <summary>host と子の起動の待機</summary>
        /// <param name="load">host を起動した load</param>
        /// <returns>host と子の process ID</returns>
        internal async Task<(int Host, int Child)> StartedAsync(Task load)
        {
            var deadline = DateTime.UtcNow + StartTimeout;
            while (!File.Exists(StartedFile) && !load.IsCompleted && DateTime.UtcNow < deadline)
                await Task.Delay(100);
            if (!File.Exists(StartedFile))
            {
                throw new InvalidOperationException(
                    "DOTNET_HOST_PATH の host が起動しなかった (load completed: "
                        + load.IsCompleted
                        + ")"
                );
            }

            var hostId = int.Parse(
                await File.ReadAllTextAsync(StartedFile),
                CultureInfo.InvariantCulture
            );
            _childId = int.Parse(
                await File.ReadAllTextAsync(Path.Combine(_directory, "child.pid")),
                CultureInfo.InvariantCulture
            );
            return (hostId, _childId.Value);
        }

        /// <summary>DOTNET_HOST_PATH の復元と残った子と script の削除</summary>
        public void Dispose()
        {
            _hostPath?.Dispose();
            if (_childId is { } childId)
            {
                try
                {
                    using var child = Process.GetProcessById(childId);
                    child.Kill();
                }
                catch (ArgumentException)
                {
                    // すでに終わった子
                }
                catch (InvalidOperationException)
                {
                    // すでに終わった子
                }
            }

            Directory.Delete(_directory, recursive: true);
        }
    }
}
