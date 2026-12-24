using System.Runtime.InteropServices;

namespace TypeModeling.Analysis.Tests;

/// <summary>利用側を模した build で起動する dotnet host の解決</summary>
/// <remarks>
/// テストを動かしている host の使用
/// build が選ぶ SDK とテストの実行との一致
/// 環境変数を読まない解決
/// 製品の実行ファイルの解決に依らない解決
/// </remarks>
internal static class DotnetHost
{
    /// <summary>dotnet host の実行ファイルの名前</summary>
    private static readonly string ExecutableName = OperatingSystem.IsWindows()
        ? "dotnet.exe"
        : "dotnet";

    /// <summary>dotnet host の実行パスの解決</summary>
    /// <returns>テストを起動した dotnet host か実行中の runtime の横の host か PATH で引く名前の順の候補の最初にある値</returns>
    /// <remarks>
    /// <c>dotnet</c> に assembly を渡して動かすテストでの process 自身の host とその install の全ての SDK
    /// runtime の directory の位置: symlink をたどった先のその runtime を持つ install
    /// 理由: 複数の SDK を束ねた install で一部の SDK しか持たない場合
    /// process が host でないときだけの使用
    /// runtime の位置: dotnet root の shared/Microsoft.NETCore.App/版
    /// host の位置: その root
    /// </remarks>
    internal static string Path()
    {
        if (
            Environment.ProcessPath is { } processPath
            && string.Equals(
                System.IO.Path.GetFileName(processPath),
                ExecutableName,
                StringComparison.Ordinal
            )
        )
        {
            return processPath;
        }

        var dotnetRoot = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory())
            .Parent
            ?.Parent
            ?.Parent;
        if (dotnetRoot is null)
            return "dotnet";

        var host = System.IO.Path.Combine(dotnetRoot.FullName, ExecutableName);
        return File.Exists(host) ? host : "dotnet";
    }
}
