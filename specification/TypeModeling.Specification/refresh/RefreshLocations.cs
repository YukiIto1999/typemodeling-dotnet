using System.Text.RegularExpressions;

namespace TypeModeling.Specification;

/// <summary>参照の文書の取得先の URL の組み立てと URL に入れる外部の値の形の検査</summary>
/// <remarks>
/// 外部の応答から読んだ版と repository と commit の URL への埋め込みの前の形の検査
/// path の節と query の値の一つずつの percent-encoding
/// 理由: 外部の値の &amp; と # と / と .. による URL の構造の書き換えの防止
/// </remarks>
public static partial class RefreshLocations
{
    private const string GitHubApiOrigin = "https://api.github.com";
    private const string RawOrigin = "https://raw.githubusercontent.com";
    private const string GitHubOrigin = "https://github.com";
    private const string NuGetFlatContainer = "https://api.nuget.org/v3-flatcontainer";
    private const string RustDocOrigin = "https://doc.rust-lang.org";

    /// <summary>git の commit の名前(小文字の 16 進の SHA-1 か SHA-256)の検査</summary>
    /// <param name="value">外部から読んだ値</param>
    /// <returns>検査した値</returns>
    /// <exception cref="FormatException">形が外れるとき</exception>
    public static string Commit(string value) => Checked(value, CommitShape(), "git の commit");

    /// <summary>安定版の版(数字の 3 節か 4 節)の検査</summary>
    /// <param name="value">外部から読んだ値</param>
    /// <returns>検査した値</returns>
    /// <exception cref="FormatException">形が外れるとき</exception>
    public static string StableVersion(string value) =>
        Checked(value, StableVersionShape(), "安定版の版");

    /// <summary>GitHub の repository の owner/name の検査</summary>
    /// <param name="value">外部から読んだ値</param>
    /// <returns>検査した値</returns>
    /// <exception cref="FormatException">形が外れるとき</exception>
    public static string Repository(string value) =>
        Checked(value, RepositoryShape(), "GitHub の repository(owner/name)");

    /// <summary>GitHub の repository の URL からの owner/name</summary>
    /// <param name="url">nuspec の repository の注釈の URL</param>
    /// <returns>検査した owner/name
    /// 末尾の .git の除去</returns>
    /// <exception cref="FormatException">https の github.com の repository の URL でないとき</exception>
    public static string RepositoryOf(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (
            url
            is not {
                IsAbsoluteUri: true,
                Scheme: "https",
                Host: "github.com",
                IsDefaultPort: true,
                UserInfo: "",
                Query: "",
                Fragment: ""
            }
        )
        {
            throw new FormatException(
                $"repository の URL {url} が https の github.com の URL でない"
            );
        }

        var path = url.AbsolutePath.Trim('/');
        return Repository(path.EndsWith(".git", StringComparison.Ordinal) ? path[..^4] : path);
    }

    /// <summary>GitHub の REST API の repository の下の URL</summary>
    /// <param name="repository">owner/name</param>
    /// <param name="segments">repos/owner/name の後の path の節</param>
    /// <returns>節ごとに符号化した URL</returns>
    public static Uri GitHubRepositoryApi(string repository, params string[] segments) =>
        At(GitHubApiOrigin, ["repos", .. Owned(repository), .. segments]);

    /// <summary>raw.githubusercontent.com の commit の下の file の URL</summary>
    /// <param name="repository">owner/name</param>
    /// <param name="commit">commit の名前</param>
    /// <param name="path">/ で区切った repository の中の path</param>
    /// <returns>節ごとに符号化した URL</returns>
    public static Uri Raw(string repository, string commit, string path) =>
        At(RawOrigin, [.. Owned(repository), Commit(commit), .. Segments(path)]);

    /// <summary>github.com の commit の下の file の URL</summary>
    /// <param name="repository">owner/name</param>
    /// <param name="commit">commit の名前</param>
    /// <param name="path">/ で区切った repository の中の path</param>
    /// <returns>節ごとに符号化した URL</returns>
    public static Uri Blob(string repository, string commit, string path) =>
        At(GitHubOrigin, [.. Owned(repository), "blob", Commit(commit), .. Segments(path)]);

    /// <summary>NuGet の flat container の下の URL</summary>
    /// <param name="segments">v3-flatcontainer の後の path の節</param>
    /// <returns>節ごとに符号化した URL</returns>
    public static Uri NuGet(params string[] segments) => At(NuGetFlatContainer, segments);

    /// <summary>doc.rust-lang.org の channel の下の page の URL</summary>
    /// <param name="channel">stable か版</param>
    /// <param name="path">/ で区切った channel の下の path</param>
    /// <returns>節ごとに符号化した URL</returns>
    public static Uri RustDoc(string channel, string path) =>
        At(RustDocOrigin, [channel, .. Segments(path)]);

    /// <summary>query の一つの項目の付加</summary>
    /// <param name="location">query の無い URL</param>
    /// <param name="name">項目の名前</param>
    /// <param name="value">項目の値</param>
    /// <returns>名前と値を個別に符号化した query の付いた URL</returns>
    public static Uri WithQuery(Uri location, string name, string value)
    {
        ArgumentNullException.ThrowIfNull(location);
        return location.Query.Length == 0
            ? new Uri(
                $"{location.AbsoluteUri}?{Uri.EscapeDataString(name)}={Uri.EscapeDataString(value)}"
            )
            : throw new ArgumentException($"{location} が既に query を持つ", nameof(location));
    }

    private static Uri At(string origin, IEnumerable<string> segments) =>
        new($"{origin}/{string.Join('/', segments.Select(Segment))}");

    /// <summary>一つの節の符号化
    /// 空と . と .. の拒否(path の構造の書き換えの防止)</summary>
    private static string Segment(string segment) =>
        segment is "" or "." or ".."
            ? throw new FormatException($"URL の path の節 '{segment}' が空か . か ..")
            : Uri.EscapeDataString(segment);

    private static string[] Segments(string path) => path.Split('/');

    private static string[] Owned(string repository) => Repository(repository).Split('/');

    private static string Checked(string value, Regex shape, string kind) =>
        shape.IsMatch(value) ? value : throw new FormatException($"{kind}の形でない値 '{value}'");

    [GeneratedRegex(@"\A[0-9a-f]{40}(?:[0-9a-f]{24})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex CommitShape();

    [GeneratedRegex(@"\A[0-9]+(?:\.[0-9]+){2,3}\z", RegexOptions.CultureInvariant)]
    private static partial Regex StableVersionShape();

    // owner は英数字で始まる英数字と - の 39 文字まで
    // name は英数字と . と _ と - の 100 文字までで . と .. を除くもの
    [GeneratedRegex(
        @"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/(?!\.{1,2}\z)[A-Za-z0-9._-]{1,100}\z",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex RepositoryShape();
}
