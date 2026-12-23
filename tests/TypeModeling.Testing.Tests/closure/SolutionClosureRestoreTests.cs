using System.Globalization;
using System.Text.RegularExpressions;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>solution 閉包の restore の要否と build 出力の置き場の実 process 検証</summary>
[NotInParallel]
public sealed class SolutionClosureRestoreTests
{
    /// <summary>loader が build 出力を置く一時 directory の名前の接頭辞</summary>
    private const string OutputPrefix = "typemodeling-solution-closure-";

    /// <summary>restore を拒む target が出す error の文言</summary>
    private const string RefusalMarker = "typemodeling-fixture-restore-refused";

    /// <summary>閉包の全 project の restore 結果があるときの restore なしの build と 1 つでも欠けたときの restore</summary>
    /// <returns>restore の要否の検証の完了</returns>
    [Test]
    public async Task Restore_runs_only_when_a_closure_project_lacks_its_assets()
    {
        using var fixture = new TemporarySolutionFixture();
        await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None);
        RefuseRestore(fixture);

        var closure = await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None);

        await Assert
            .That(closure.Projects.Select(project => project.ProjectPath))
            .IsEquivalentTo([
                "../external/External.csproj",
                "App/App.csproj",
                "Library/Library.csproj",
            ]);

        File.Delete(Path.Combine(fixture.RepoRoot, "Library", "obj", "project.assets.json"));

        var exception = await Assert
            .That(async () =>
                await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
            )
            .ThrowsExactly<InvalidOperationException>();
        await Assert
            .That(exception!.Message)
            .StartsWith("closed hierarchy検査用のsolution restoreに失敗した。\n");
        await Assert.That(exception.Message).Contains(RefusalMarker);
    }

    /// <summary>
    /// load による終了した process が残した build 出力の消去と動いている process の出力の保持
    /// process ID と予測できない末尾で名付けた所有者だけが使える directory への自分の出力の配置
    /// </summary>
    /// <returns>build 出力の置き場の検証の完了</returns>
    [Test]
    public async Task Loading_removes_outputs_of_exited_processes_and_keeps_those_of_running_ones()
    {
        using var fixture = new TemporarySolutionFixture();
        RefuseRestore(fixture);
        var processId = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
        // どの OS でも動いている process ID にならない int.MaxValue
        var abandoned = Path.Combine(
            Path.GetTempPath(),
            OutputPrefix + int.MaxValue + "-" + Guid.NewGuid().ToString("N")
        );
        var running = Path.Combine(
            Path.GetTempPath(),
            OutputPrefix + processId + "-" + Guid.NewGuid().ToString("N")
        );
        foreach (var directory in (string[])[abandoned, running])
        {
            Directory.CreateDirectory(Path.Combine(directory, "Debug"));
            await File.WriteAllTextAsync(Path.Combine(directory, "Debug", "Output.dll"), "");
        }

        var before = OwnOutputs();
        string[] created = [];
        try
        {
            await Assert
                .That(async () =>
                    await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None)
                )
                .ThrowsExactly<InvalidOperationException>()
                .WithMessageContaining(RefusalMarker);
            created = OwnOutputs().Except(before).ToArray();

            await Assert.That(Directory.Exists(abandoned)).IsFalse();
            await Assert.That(Directory.Exists(running)).IsTrue();
            await Assert.That(created.Length).IsEqualTo(1);
            await Assert
                .That(
                    Regex.IsMatch(
                        Path.GetFileName(created[0]),
                        "^" + OutputPrefix + processId + "-[0-9A-Za-z]+$",
                        RegexOptions.None,
                        TimeSpan.FromSeconds(1)
                    )
                )
                .IsTrue();
            // Windows の一時 directory は利用者ごとにあり Unix の file mode を持たないこと
            if (!OperatingSystem.IsWindows())
            {
                await Assert
                    .That(File.GetUnixFileMode(created[0]))
                    .IsEqualTo(
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                    );
            }
        }
        finally
        {
            foreach (
                var directory in created.Append(abandoned).Append(running).Where(Directory.Exists)
            )
                Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>この process が名前に載る build 出力の directory</summary>
    /// <returns>一時 directory にある directory の絶対パス</returns>
    private static string[] OwnOutputs() =>
        Directory.GetDirectories(
            Path.GetTempPath(),
            OutputPrefix + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + "*"
        );

    /// <summary>solution の restore を error で止める target の書き込み</summary>
    /// <param name="fixture">restore を止める fixture</param>
    private static void RefuseRestore(TemporarySolutionFixture fixture) =>
        fixture.WriteRepositoryFile(
            "Directory.Solution.targets",
            $"""
            <Project>
              <Target Name="RefuseRestore" BeforeTargets="Restore">
                <Error Text="{RefusalMarker}" />
              </Target>
            </Project>
            """
        );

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
}
