using System.Diagnostics;
using System.Runtime.Versioning;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Closure;
using TypeModeling.Testing.MsBuild;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>MSBuild の評価の JSON の、問うていない項目と欠けた項目の扱いの検証</summary>
/// <remarks>DOTNET_HOST_PATH と process の trace の listener を差し替えるため、他のテストと並行させない</remarks>
[NotInParallel]
[UnsupportedOSPlatform("windows")]
public sealed partial class SolutionClosureMsBuildOutputTests
{
    /// <summary>警告を返すJSONの評価</summary>
    /// <remarks>TypeModelingProjectPath を空で返すので、loader は未知の項目を読み飛ばしたあと、参照を解決できずに止まる</remarks>
    private const string EvaluationWithUnknownFields =
        """{"Properties":{"MSBuildProjectName":"Contract.Types","TypeModelingProjectPath":"","Extra":"x"},"Items":{"Unasked":[]},"Diagnostics":[]}""";

    /// <summary>読み込みと警告の届きを待つ上限</summary>
    private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(30);

    /// <summary>問うていない項目は拒まずに無視し、無視した項目の名前を trace の警告に残すこと</summary>
    /// <returns>未知の項目の記録の検証の完了</returns>
    [Test]
    public async Task Unknown_fields_of_the_evaluation_are_ignored_and_their_names_are_traced()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShape();
        using var host = new FakeDotnet(EvaluationWithUnknownFields);
        using var warnings = new RecordingListener();
        Trace.Listeners.Add(warnings);
        try
        {
            await LoadFailsAtTheUnresolvedReference(fixture);
            // 書き出しは呼び出し元から切り離されているので、届くまで待つ
            await Assert
                .That(await warnings.WaitForAsync(
                    "generated/types/Contract.Types.csprojのMSBuild評価のJSONの未知の項目を無視した: Properties.Extra, Items.Unasked, Diagnostics",
                    StepTimeout))
                .IsTrue();
        }
        finally
        {
            Trace.Listeners.Remove(warnings);
        }
    }

    /// <summary>利用側の trace の listener が例外を投げても、読み込みの結果は変わらないこと。書き込みのたびに例外を投げる listener を注入する</summary>
    /// <returns>listener の例外の切り離しの検証の完了</returns>
    [Test]
    public async Task A_throwing_trace_listener_does_not_change_the_load_result()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShape();
        using var host = new FakeDotnet(EvaluationWithUnknownFields);
        using var throwing = new ThrowingListener();
        Trace.Listeners.Add(throwing);
        try
        {
            await LoadFailsAtTheUnresolvedReference(fixture);
        }
        finally
        {
            Trace.Listeners.Remove(throwing);
        }
    }

    /// <summary>利用側の trace の listener が書き込みで止まっても、読み込みは待たないこと。解放まで書き込みを止める listener を注入する</summary>
    /// <returns>listener の待機の切り離しの検証の完了</returns>
    [Test]
    public async Task A_blocking_trace_listener_does_not_hold_the_load()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShape();
        using var host = new FakeDotnet(EvaluationWithUnknownFields);
        using var blocking = new BlockingListener();
        Trace.Listeners.Add(blocking);
        try
        {
            await LoadFailsAtTheUnresolvedReference(fixture);
        }
        finally
        {
            // 書き込みは Trace の全体の lock を持つので、解放してから listener を外す
            blocking.Release();
            Trace.Listeners.Remove(blocking);
        }
    }

    /// <summary>止まった listener の後ろの待ち行列は上限を超えた警告を捨てて数を後から報告し、依頼する側は待たないこと</summary>
    /// <returns>有界の待ち行列の検証の完了</returns>
    [Test]
    public async Task Warnings_beyond_the_bound_are_dropped_and_counted_while_a_listener_blocks()
    {
        using var blocking = new BlockingListener();
        using var warnings = new RecordingListener();
        Trace.Listeners.Add(blocking);
        Trace.Listeners.Add(warnings);
        try
        {
            // 上限の 64 を超える依頼も待たずに返る
            for (var index = 0; index < 200; index++)
                TraceWarnings.Post($"止まった listener の後ろの警告 {index}");
            blocking.Release();

            await Assert.That(await warnings.WaitForAsync("TypeModeling.Testing の書き出せなかった警告", StepTimeout)).IsTrue();
        }
        finally
        {
            blocking.Release();
            Trace.Listeners.Remove(blocking);
            Trace.Listeners.Remove(warnings);
        }
    }

    /// <summary>未知の項目を読み飛ばしたあと、参照を解決できずに読み込みが失敗することの確認</summary>
    /// <param name="fixture">走査する fixture</param>
    /// <returns>確認の完了</returns>
    private static async Task LoadFailsAtTheUnresolvedReference(TemporarySolutionFixture fixture) =>
        await Assert
            .That(async () => await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None).WaitAsync(StepTimeout))
            .ThrowsExactly<InvalidOperationException>()
            .WithMessageContaining("inventoryが静的に解決できないProjectReference");

    /// <summary>問うた property の欠けた評価は、読む途中の例外でなく評価の失敗として届くこと</summary>
    /// <returns>欠けた項目の検証の完了</returns>
    [Test]
    public async Task An_evaluation_without_an_asked_property_fails_the_load()
    {
        using var fixture = new TemporarySolutionFixture();
        fixture.UseGeneratedContractShape();
        using var host = new FakeDotnet("""{"Properties":{"MSBuildProjectName":"Contract.Types"}}""");

        await Assert
            .That(async () => await SolutionClosureLoader.LoadAsync(Scan(fixture), CancellationToken.None))
            .ThrowsExactly<InvalidOperationException>()
            .WithMessageContaining(
                "generated/types/Contract.Types.csprojのMSBuild評価のJSONに問うたpropertyが無い: TypeModelingProjectPath");
    }

    /// <summary>fixture の solution を走査する設定</summary>
    /// <param name="fixture">走査する fixture</param>
    /// <returns>除外のない走査の設定</returns>
    private static SolutionClosureScan Scan(TemporarySolutionFixture fixture) =>
        new(
            fixture.RepoRoot,
            fixture.SolutionFileName,
            "Debug",
            new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>DOTNET_HOST_PATH に置く、どの引数にも同じ評価の JSON を返す偽の dotnet host</summary>
    private sealed class FakeDotnet : IDisposable
    {
        /// <summary>偽の host を置く directory</summary>
        private readonly string _directory = Directory.CreateTempSubdirectory("typemodeling-fake-msbuild-").FullName;

        /// <summary>DOTNET_HOST_PATH の差し替え</summary>
        private readonly EnvironmentVariableOverride _hostPath;

        /// <summary>偽の host の作成と DOTNET_HOST_PATH の差し替え</summary>
        /// <param name="json">標準出力に書く評価の JSON。MSBuild と同じく、前に警告の行を置く</param>
        internal FakeDotnet(string json)
        {
            var script = Path.Combine(_directory, "dotnet");
            File.WriteAllText(script, $"#!/bin/sh\necho 'warning MSB0000: 評価の前の行'\ncat <<'EOF'\n{json}\nEOF\n");
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            _hostPath = new EnvironmentVariableOverride("DOTNET_HOST_PATH", script);
        }

        /// <summary>DOTNET_HOST_PATH の復元と偽の host の削除</summary>
        public void Dispose()
        {
            _hostPath.Dispose();
            Directory.Delete(_directory, recursive: true);
        }
    }
}
