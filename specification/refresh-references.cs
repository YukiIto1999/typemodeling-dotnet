#:project TypeModeling.Specification/TypeModeling.Specification.csproj
#:property RestorePackagesWithLockFile=false

// 参照の文書の節の一覧(TypeModeling.Specification/references/{Source.Id}.sections)の文書の今の版からの書き直し
// 文書: TypeModeling.Specification の Catalog が集めた Source
// 版の決め手: Source.Origin
// (GitHub の branch の先頭の commit・NuGet の package の最新の安定版・Rust の最新の安定版)
// 宣言から消えた文書の一覧の削除
// 差分の git diff での確認と増えた節の能力か除外への写しの後の commit
// 取得の取り決め(相手の一覧と robots.txt と転送と速度と時間と大きさの上限)の持ち主は PoliteClient
// 読んだ JSON の未知の項目の名前と応答の Deprecation と Sunset の告知の受信ごとの標準エラーへの書き出し
// 取得の失敗での停止の前の受信済みの告知と未知の項目の書き出し
// 外部から読んだ版と repository と commit の形の検査と URL への節ごとの符号化(RefreshLocations)
// 廃止の告知があるときの一覧を書き終えた後の終了コード 1 での終了
//
//   dotnet run specification/refresh-references.cs

using System.Runtime.CompilerServices;
using System.Xml.Linq;
using TypeModeling.Specification;

const string RustRepository = "rust-lang/rust";
const string RustReference = "rust-lang/reference";
string[] rustReferenceSubmodule = ["src", "doc", "reference"];

// 読む JSON の最上位の項目
// これに無い項目の読まずに名前だけの報告
string[] nugetIndexMembers = ["versions"];
string[] releaseMembers =
[
    "url",
    "html_url",
    "assets_url",
    "upload_url",
    "tarball_url",
    "zipball_url",
    "discussion_url",
    "id",
    "node_id",
    "tag_name",
    "target_commitish",
    "name",
    "body",
    "draft",
    "prerelease",
    "immutable",
    "created_at",
    "updated_at",
    "published_at",
    "author",
    "assets",
    "reactions",
    "mentions_count",
];
string[] contentMembers =
[
    "type",
    "submodule_git_url",
    "size",
    "name",
    "path",
    "sha",
    "url",
    "git_url",
    "html_url",
    "download_url",
    "_links",
];

var policy = new RefreshPolicy
{
    // robots.txt の group を選ぶ名前(RFC 9309 の product token)と運用者への連絡先
    ProductToken = "typemodeling-dotnet-refresh-references",
    Contact = "+https://github.com/YukiIto1999/typemodeling-dotnet/issues",
    // 取得する相手の全て
    // github.com は一覧に書く location だけで取得の対象外
    AllowedOrigins = new HashSet<string>(StringComparer.Ordinal)
    {
        "https://api.github.com",
        "https://raw.githubusercontent.com",
        "https://api.nuget.org",
        "https://doc.rust-lang.org",
    },
};
var directory = Directory
    .CreateDirectory(
        Path.Combine(
            Path.GetDirectoryName(EntryFile())!,
            "TypeModeling.Specification",
            "references"
        )
    )
    .FullName;
using var client = new PoliteClient(policy, Console.Error);
var commits = new Dictionary<(string Repository, string Branch), string>();
var packages = new Dictionary<string, (string Version, string Repository, string Commit)>(
    StringComparer.OrdinalIgnoreCase
);
(string Version, string ReferenceCommit)? rust = null;
var written = new HashSet<string>(StringComparer.Ordinal);

foreach (var source in Catalog.Current.Sources.Select(entry => entry.Value))
{
    var (location, revision, sections) = source.Origin switch
    {
        Origin.GitHubFile file => await FetchGitHubFile(file),
        Origin.NuGetPackage package => await FetchPackageFile(package),
        Origin.RustReference reference => await FetchRustReference(reference),
        Origin.RustDoc doc => await FetchRustDoc(doc),
    };
    var path = Path.Combine(directory, $"{source.Id}.sections");
    await File.WriteAllTextAsync(path, SectionList.Format(source, location, revision, sections));
    written.Add(path);
}

foreach (
    var stale in Directory
        .EnumerateFiles(directory, "*.sections")
        .Where(path => !written.Contains(path))
)
{
    File.Delete(stale);
}

return client.ExitCode;

async Task<(Uri Location, string Revision, IReadOnlyList<OutlineSection> Sections)> FetchGitHubFile(
    Origin.GitHubFile file
)
{
    var commit = await Commit(file.Repository, file.Branch);
    return (
        RefreshLocations.Blob(file.Repository, commit, file.Path),
        commit,
        Outlined(await Raw(file.Repository, commit, file.Path), file.Outline)
    );
}

async Task<(
    Uri Location,
    string Revision,
    IReadOnlyList<OutlineSection> Sections
)> FetchPackageFile(Origin.NuGetPackage package)
{
    var (version, repository, commit) = await Package(package.PackageId);
    return (
        RefreshLocations.Blob(repository, commit, package.Path),
        version,
        Outlined(await Raw(repository, commit, package.Path), package.Outline)
    );
}

async Task<(
    Uri Location,
    string Revision,
    IReadOnlyList<OutlineSection> Sections
)> FetchRustReference(Origin.RustReference reference)
{
    var (version, commit) = await Rust();
    return (
        RefreshLocations.Blob(RustReference, commit, reference.Path),
        version,
        RustReferenceOutline.Read(await Raw(RustReference, commit, reference.Path))
    );
}

// doc.rust-lang.org の robots.txt が版の下の path(/1.)を禁じるための stable の下の page の取得
// page の channel が最新の安定版と同じことを確かめた後の版の下の location としての記録
async Task<(Uri Location, string Revision, IReadOnlyList<OutlineSection> Sections)> FetchRustDoc(
    Origin.RustDoc doc
)
{
    var (version, _) = await Rust();
    var stable = RefreshLocations.RustDoc("stable", doc.Path);
    var page = await client.Get(stable);
    var channel = RustDocOutline.Channel(page);
    return channel == version
        ? (RefreshLocations.RustDoc(version, doc.Path), version, RustDocOutline.Read(page))
        : throw new InvalidOperationException(
            $"{stable} の channel {channel ?? "(rustdoc-vars の data-channel が無い)"} が最新の安定版 {version} でない"
        );
}

static IReadOnlyList<OutlineSection> Outlined(string text, Outline outline) =>
    outline switch
    {
        Outline.MarkdownHeadings => MarkdownOutline.Read(text),
        Outline.FSharpSignature => FSharpSignatureOutline.Read(text),
    };

Task<string> Raw(string repository, string commit, string path) =>
    client.Get(RefreshLocations.Raw(repository, commit, path));

async Task<string> Commit(string repository, string branch)
{
    if (!commits.TryGetValue((repository, branch), out var commit))
    {
        var sha = await client.Get(
            RefreshLocations.GitHubRepositoryApi(repository, "commits", branch),
            "application/vnd.github.sha"
        );
        commit = RefreshLocations.Commit(sha.Trim());
        commits[(repository, branch)] = commit;
    }

    return commit;
}

// 最新の安定版とその版を build した repository と commit
// repository: nuspec の注釈の https の github.com の URL の owner/name
async Task<(string Version, string Repository, string Commit)> Package(string id)
{
    if (!packages.TryGetValue(id, out var package))
    {
        var lowered = id.ToLowerInvariant();
        var index = await client.GetJson(
            RefreshLocations.NuGet(lowered, "index.json"),
            null,
            nugetIndexMembers
        );
        var version = RefreshLocations.StableVersion(
            index
                .GetProperty("versions")
                .EnumerateArray()
                .Select(entry => entry.GetString()!)
                .Last(entry => !entry.Contains('-'))
        );
        var nuspec = XDocument.Parse(
            await client.Get(RefreshLocations.NuGet(lowered, version, $"{lowered}.nuspec"))
        );
        var annotation = nuspec
            .Descendants()
            .Single(element => element.Name.LocalName == "repository");
        var repository = RefreshLocations.RepositoryOf(
            new Uri((string)annotation.Attribute("url")!)
        );
        package = (
            version,
            repository,
            RefreshLocations.Commit((string)annotation.Attribute("commit")!)
        );
        packages[id] = package;
    }

    return package;
}

// Rust の最新の安定版とその版の tag が submodule として指す Rust reference の commit
async Task<(string Version, string ReferenceCommit)> Rust()
{
    if (rust is not { } found)
    {
        const string accept = "application/vnd.github+json";
        var release = await client.GetJson(
            RefreshLocations.GitHubRepositoryApi(RustRepository, "releases", "latest"),
            accept,
            releaseMembers
        );
        var version = RefreshLocations.StableVersion(release.GetProperty("tag_name").GetString()!);
        var contents = RefreshLocations.GitHubRepositoryApi(
            RustRepository,
            ["contents", .. rustReferenceSubmodule]
        );
        var submodule = await client.GetJson(
            RefreshLocations.WithQuery(contents, "ref", version),
            accept,
            contentMembers
        );
        found = (version, RefreshLocations.Commit(submodule.GetProperty("sha").GetString()!));
        rust = found;
    }

    return found;
}

static string EntryFile([CallerFilePath] string path = "") => path;
