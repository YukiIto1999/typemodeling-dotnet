using System.Runtime.InteropServices;

namespace TypeModeling.Analysis.Tests;

/// <summary>利用側を模した build で起動する dotnet host の解決</summary>
/// <remarks>
/// テストを動かしている host を使い、build が選ぶ SDK をテストの実行と揃える。
/// 環境変数は読まず、製品の実行ファイルの解決にも依らない。
/// </remarks>
internal static class DotnetHost
{
    /// <summary>dotnet host の実行ファイルの名前</summary>
    private static readonly string ExecutableName = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";

    /// <summary>dotnet host の実行パスの解決</summary>
    /// <returns>テストを起動した dotnet host、無ければ実行中の runtime の横の host、それも無ければ PATH で引く名前</returns>
    /// <remarks>
    /// <c>dotnet</c> に assembly を渡して動かすテストでは、process 自身が host であり、その install の SDK を全て見る。
    /// runtime の directory は symlink をたどった先の、その runtime を持つ install にあり、
    /// 複数の SDK を束ねた install では一部の SDK しか持たないことがあるので、process が host でないときだけ使う。
    /// runtime は dotnet root の shared/Microsoft.NETCore.App/版 にあり、host はその root に置かれる。
    /// </remarks>
    internal static string Path()
    {
        if (Environment.ProcessPath is { } processPath
            && string.Equals(System.IO.Path.GetFileName(processPath), ExecutableName, StringComparison.Ordinal))
        {
            return processPath;
        }

        var dotnetRoot = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory()).Parent?.Parent?.Parent;
        if (dotnetRoot is null)
            return "dotnet";

        var host = System.IO.Path.Combine(dotnetRoot.FullName, ExecutableName);
        return File.Exists(host) ? host : "dotnet";
    }
}
