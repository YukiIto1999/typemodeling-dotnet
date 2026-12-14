using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>loader が起動する dotnet host の選び方と、その process の止め方の実 process 検証</summary>
/// <remarks>process の環境変数を書き換えるため、他のテストと並行させない</remarks>
[NotInParallel]
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "ApiDesign",
    "RS0030:Do not use banned APIs",
    Justification = "検証の対象が呼び出し元の process の環境変数で、設定の値ではない"
)]
public sealed class SolutionClosureDotnetHostTests
{
    /// <summary>host の process が起動を知らせるまで待つ上限</summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60);

    /// <summary>kill した process が消えるまで待つ上限</summary>
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(10);

    /// <summary>DOTNET_HOST_PATH も PATH も host を示さないとき、実行中の runtime の横にある host を使うこと</summary>
    /// <returns>host の解決の検証の完了</returns>
    [Test]
    public async Task The_host_beside_the_running_runtime_is_used_when_no_variable_names_one()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShapeWithUnevaluableTypes();
        var hostPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        var path = Environment.GetEnvironmentVariable("PATH");
        try
        {
            Environment.SetEnvironmentVariable("DOTNET_HOST_PATH", null);
            Environment.SetEnvironmentVariable("PATH", null);

            await Assert
                .That(async () =>
                    await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
                )
                .ThrowsExactly<InvalidOperationException>()
                .WithMessageContaining("MSB4019");
        }
        finally
        {
            Environment.SetEnvironmentVariable("DOTNET_HOST_PATH", hostPath);
            Environment.SetEnvironmentVariable("PATH", path);
        }
    }

    /// <summary>呼び出し元の取り消しは、DOTNET_HOST_PATH の host とその子を止め、取り消しとして届くこと</summary>
    /// <returns>取り消しの検証の完了</returns>
    [Test]
    [UnsupportedOSPlatform("windows")]
    public async Task Caller_cancellation_kills_the_host_process_tree()
    {
        using var fixture = new TemporarySolutionFixture();
        using var host = new FakeHost();
        using var cancellation = new CancellationTokenSource();

        var load = host.Run(() => SolutionClosureLoader.LoadAsync(Scan(fixture), cancellation.Token));
        var (hostId, childId) = await host.StartedAsync(load);
        await cancellation.CancelAsync();

        await Assert.That(async () => await load).Throws<OperationCanceledException>();
        await Assert.That(await ExitedAsync(hostId)).IsTrue();
        await Assert.That(await ExitedAsync(childId)).IsTrue();
    }

    /// <summary>時間内に終わらない MSBuild の評価は、host を止めて時間切れとして届くこと</summary>
    /// <returns>時間切れの検証の完了</returns>
    [Test]
    [UnsupportedOSPlatform("windows")]
    public async Task An_evaluation_that_outlives_its_timeout_kills_the_host_and_times_out()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShape();
        using var host = new FakeHost();

        var load = host.Run(() => SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None));
        var (hostId, _) = await host.StartedAsync(load);

        await Assert
            .That(async () => await load)
            .ThrowsExactly<TimeoutException>()
            .WithMessage(
                "dotnet msbuild generated/types/Contract.Types.csproj -property:Configuration=Debug "
                    + "-getProperty:MSBuildProjectName -getProperty:TypeModelingProjectPath "
                    + "が 60000ms 以内に終了しなかった"
            );
        await Assert.That(await ExitedAsync(hostId)).IsTrue();
    }

    /// <summary>process の消滅、または親に回収されるのを待つ zombie 化の待機</summary>
    /// <param name="processId">待つ process の ID</param>
    /// <returns>上限までに消えた場合に true</returns>
    private static async Task<bool> ExitedAsync(int processId)
    {
        var deadline = DateTime.UtcNow + ExitTimeout;
        while (DateTime.UtcNow < deadline)
        {
            var stat = Path.Combine("/proc", processId.ToString(CultureInfo.InvariantCulture), "stat");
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

    /// <summary>DOTNET_HOST_PATH に置く、子を 1 つ起こして待ち続ける偽の dotnet host</summary>
    [UnsupportedOSPlatform("windows")]
    private sealed class FakeHost : IDisposable
    {
        private readonly string _directory = Directory
            .CreateTempSubdirectory("typemodeling-fake-dotnet-")
            .FullName;

        private readonly string? _originalHostPath = Environment.GetEnvironmentVariable(
            "DOTNET_HOST_PATH"
        );

        private int? _childId;

        /// <summary>偽の host を DOTNET_HOST_PATH に置いた load の開始</summary>
        /// <param name="load">load の開始</param>
        /// <returns>load の非同期完了</returns>
        internal Task<LoadedSolutionClosure> Run(Func<Task<LoadedSolutionClosure>> load)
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
            Environment.SetEnvironmentVariable("DOTNET_HOST_PATH", script);
            return load();
        }

        /// <summary>host と子の起動の待機</summary>
        /// <param name="load">host を起動した load</param>
        /// <returns>host と子の process ID</returns>
        internal async Task<(int Host, int Child)> StartedAsync(Task load)
        {
            var hostFile = Path.Combine(_directory, "host.pid");
            var deadline = DateTime.UtcNow + StartTimeout;
            while (!File.Exists(hostFile) && !load.IsCompleted && DateTime.UtcNow < deadline)
                await Task.Delay(100);
            if (!File.Exists(hostFile))
            {
                throw new InvalidOperationException(
                    "DOTNET_HOST_PATH の host が起動しなかった (load completed: " + load.IsCompleted + ")"
                );
            }

            var hostId = int.Parse(
                await File.ReadAllTextAsync(hostFile),
                CultureInfo.InvariantCulture
            );
            _childId = int.Parse(
                await File.ReadAllTextAsync(Path.Combine(_directory, "child.pid")),
                CultureInfo.InvariantCulture
            );
            return (hostId, _childId.Value);
        }

        /// <summary>DOTNET_HOST_PATH の復元と、残った子と script の削除</summary>
        public void Dispose()
        {
            Environment.SetEnvironmentVariable("DOTNET_HOST_PATH", _originalHostPath);
            if (_childId is { } childId)
            {
                try
                {
                    using var child = Process.GetProcessById(childId);
                    child.Kill();
                }
                catch (ArgumentException)
                {
                    // 子はすでに終わっている
                }
                catch (InvalidOperationException)
                {
                    // 子はすでに終わっている
                }
            }

            Directory.Delete(_directory, recursive: true);
        }
    }
}
