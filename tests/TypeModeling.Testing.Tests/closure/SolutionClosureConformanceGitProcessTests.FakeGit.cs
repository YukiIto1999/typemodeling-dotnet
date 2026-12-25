using System.Diagnostics;
using System.Globalization;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>棚卸しの検証が PATH に置く偽の git</summary>
public sealed partial class SolutionClosureConformanceGitProcessTests
{
    /// <summary>.git を持つ一時の repository と PATH をその偽の git だけにする差し替え</summary>
    private sealed class FakeGit : IDisposable
    {
        /// <summary>PATH の差し替え</summary>
        private readonly EnvironmentVariableOverride _path;

        /// <summary>repository と偽の git の作成と PATH の差し替え</summary>
        /// <param name="body">偽の git の shell script の本文
        /// 組み込みの command だけの使用と $here による自分の directory の指定</param>
        internal FakeGit(string body)
        {
            Root = Directory.CreateTempSubdirectory("typemodeling-git-process-").FullName;
            Directory.CreateDirectory(Path.Combine(Root, ".git"));
            var project = Path.Combine(Root, "src", "App", "App.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(project)!);
            File.WriteAllText(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            Bin = Directory.CreateDirectory(Path.Combine(Root, "fake-bin")).FullName;
            var script = Path.Combine(Bin, "git");
            File.WriteAllText(script, "#!/bin/sh\nhere=${0%/*}\n" + body + "\n");
            File.SetUnixFileMode(
                script,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            );
            _path = new EnvironmentVariableOverride("PATH", Bin);
        }

        /// <summary>repository root</summary>
        internal string Root { get; }

        /// <summary>偽の git を置いた directory</summary>
        internal string Bin { get; }

        /// <summary>偽の git が書いた process ID の待機</summary>
        /// <param name="fileName">process ID を書く file の名前</param>
        /// <param name="inventory">git を起動した棚卸し</param>
        /// <returns>書かれた process ID</returns>
        internal async Task<int> ProcessIdAsync(string fileName, Task inventory)
        {
            var path = Path.Combine(Bin, fileName);
            var deadline = DateTime.UtcNow + StepTimeout;
            while (true)
            {
                // git の終わりの前に書かれた file を見落とさないための file より先の判定
                var last = inventory.IsCompleted || DateTime.UtcNow >= deadline;
                // shell が file を作ってから書くための空の間の待機
                if (
                    File.Exists(path)
                    && int.TryParse(
                        await File.ReadAllTextAsync(path),
                        CultureInfo.InvariantCulture,
                        out var processId
                    )
                )
                {
                    return processId;
                }

                if (last)
                {
                    throw new InvalidOperationException(
                        $"偽の git が {fileName} を書かなかった (inventory completed: {inventory.IsCompleted})"
                    );
                }

                await Task.Delay(50);
            }
        }

        /// <summary>PATH の復元と検証が失敗して残った偽の git とその子の停止と repository の削除</summary>
        public void Dispose()
        {
            _path.Dispose();
            foreach (var pidFile in Directory.EnumerateFiles(Bin, "*.pid"))
            {
                if (
                    !int.TryParse(
                        File.ReadAllText(pidFile),
                        CultureInfo.InvariantCulture,
                        out var processId
                    )
                )
                    continue;
                try
                {
                    using var process = Process.GetProcessById(processId);
                    process.Kill();
                }
                catch (ArgumentException)
                {
                    // すでに終わった process
                }
                catch (InvalidOperationException)
                {
                    // すでに終わった process
                }
            }

            Directory.Delete(Root, recursive: true);
        }
    }
}
