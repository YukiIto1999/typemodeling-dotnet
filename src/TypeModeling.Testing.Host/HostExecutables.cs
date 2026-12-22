using System.Runtime.InteropServices;

namespace TypeModeling.Testing.Host;

/// <summary>TypeModeling.Testing とそのテストが子の process として起動する実行ファイルの解決</summary>
/// <remarks>
/// TypeModeling.Testing の環境変数の読み取りはこの型だけが行い、この project の BannedSymbols.txt だけが許す。
/// テストの project も、起動する git と dotnet をこの型で探し、自分では環境変数を読まない。
/// 読むのは実行ファイルを探す host の慣習の変数(PATH、DOTNET_HOST_PATH)だけで、設定の値は読まない。
/// </remarks>
internal static class HostExecutables
{
    /// <summary>PATH 上の git 実行ファイルの解決</summary>
    /// <returns>git 実行ファイルの絶対 path</returns>
    internal static string Git() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(directory =>
                Path.Combine(directory, OperatingSystem.IsWindows() ? "git.exe" : "git")
            )
            .FirstOrDefault(File.Exists)
        ?? throw new InvalidOperationException("PATH から git を見つけられない");

    /// <summary>dotnet host 実行パスの解決</summary>
    /// <returns>DOTNET_HOST_PATH の host、無ければ実行中の runtime の横の host、それも無ければ PATH で引く名前</returns>
    internal static string Dotnet()
    {
        var configuredPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (!string.IsNullOrWhiteSpace(configuredPath))
            return configuredPath;

        var runtimeDirectory = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory());
        var dotnetRoot = runtimeDirectory.Parent?.Parent?.Parent;
        if (dotnetRoot is not null)
        {
            var executableName = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
            var runtimeHostPath = Path.Combine(dotnetRoot.FullName, executableName);
            if (File.Exists(runtimeHostPath))
                return runtimeHostPath;
        }

        return "dotnet";
    }
}
