namespace TypeModeling.Testing.Closure;

/// <summary>複数の target framework を持つ project から、実行中の runtime で読む出力の選択</summary>
internal static class RuntimeTargetFramework
{
    /// <summary>runtime が読める .NET Standard の上限</summary>
    private static readonly Version NetStandardLimit = new(2, 1);

    /// <summary>runtime で読める target framework のうち、runtime に最も近いものの選択</summary>
    /// <remarks>
    /// .NET 5 以降と .NET Core は runtime の version 以下を、.NET Standard は 2.1 以下を読めるものとし、.NET Framework は読めないものとする。
    /// .NET Core 系を .NET Standard より、version の高いものを低いものより、platform の無いものをあるものより先に選ぶ。
    /// </remarks>
    /// <param name="projectPath">solution root からの project 相対パス</param>
    /// <param name="targetFrameworks">MSBuild が評価した TargetFrameworks の値</param>
    /// <param name="runtimeVersion">実行中の runtime の version</param>
    /// <returns>選んだ target framework</returns>
    /// <exception cref="InvalidOperationException">runtime で読める target framework が無い</exception>
    internal static string Nearest(string projectPath, string targetFrameworks, Version runtimeVersion)
    {
        var runtime = new Version(runtimeVersion.Major, runtimeVersion.Minor);
        return targetFrameworks
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(targetFramework => Candidate.Parse(targetFramework))
                .OfType<Candidate>()
                .Where(candidate => candidate.Version <= (candidate.IsNetCore ? runtime : NetStandardLimit))
                .OrderByDescending(candidate => candidate.IsNetCore)
                .ThenByDescending(candidate => candidate.Version)
                .ThenBy(candidate => candidate.HasPlatform)
                .Select(candidate => candidate.TargetFramework)
                .FirstOrDefault()
            ?? throw new InvalidOperationException(
                $"{projectPath} の TargetFrameworks ({targetFrameworks}) に、実行中の runtime (.NET {runtime}) で読める target framework が無い。");
    }

    /// <summary>.NET Core 系か .NET Standard の target framework</summary>
    /// <param name="TargetFramework">project に書かれた target framework</param>
    /// <param name="IsNetCore">.NET 5 以降か .NET Core であること</param>
    /// <param name="Version">framework の version</param>
    /// <param name="HasPlatform">platform を指定していること</param>
    private sealed record Candidate(
        string TargetFramework,
        bool IsNetCore,
        Version Version,
        bool HasPlatform)
    {
        /// <summary>target framework の接頭辞と .NET Core 系であることの対。長い接頭辞を先に照合する</summary>
        private static readonly (string Prefix, bool IsNetCore)[] Families =
        [
            ("netstandard", false),
            ("netcoreapp", true),
            ("net", true),
        ];

        /// <summary>target framework の読み取り</summary>
        /// <param name="targetFramework">project に書かれた target framework</param>
        /// <returns>読み取った target framework。.NET Framework と読み取れない記述は null</returns>
        internal static Candidate? Parse(string targetFramework)
        {
            var separator = targetFramework.IndexOf('-', StringComparison.Ordinal);
            var framework = (separator < 0 ? targetFramework : targetFramework[..separator])
                .ToLowerInvariant();
            foreach (var (prefix, isNetCore) in Families)
            {
                if (!framework.StartsWith(prefix, StringComparison.Ordinal))
                    continue;
                // .NET Framework の net472 などは点を持たないので、version として読めない
                return Version.TryParse(framework[prefix.Length..], out var version)
                    ? new Candidate(targetFramework, isNetCore, version, separator >= 0)
                    : null;
            }

            return null;
        }
    }
}
