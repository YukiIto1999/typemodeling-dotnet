#:project TypeModeling.Specification/TypeModeling.Specification.csproj
#:property RestorePackagesWithLockFile=false

// 参照の文書の節の一覧(TypeModeling.Specification/references/{Source.Id}.sections)を、文書の今の版から書き直す。
// 文書は TypeModeling.Specification の Catalog が集めた Source で、版は Source.Origin が決める
// (GitHub の branch の先頭の commit、NuGet の package の最新の安定版、Rust の最新の安定版)。
// 宣言から消えた文書の一覧は消す。差分は git diff で確かめ、増えた節を能力か除外に写してから commit する。
//
//   dotnet run specification/refresh-references.cs

using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Xml.Linq;
using TypeModeling.Specification;

const string RustRepository = "rust-lang/rust";
const string RustReferenceSubmodule = "src/doc/reference";

var directory = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(EntryFile())!, "TypeModeling.Specification", "references")).FullName;
using var http = new HttpClient();
http.DefaultRequestHeaders.UserAgent.ParseAdd("typemodeling-dotnet-refresh-references");
var commits = new Dictionary<(string Repository, string Branch), string>();
var packages = new Dictionary<string, (string Version, string Repository, string Commit)>(StringComparer.OrdinalIgnoreCase);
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

foreach (var stale in Directory.EnumerateFiles(directory, "*.sections").Where(path => !written.Contains(path)))
{
    File.Delete(stale);
}

async Task<(Uri Location, string Revision, IReadOnlyList<OutlineSection> Sections)> FetchGitHubFile(Origin.GitHubFile file)
{
    var commit = await Commit(file.Repository, file.Branch);
    return (Blob(file.Repository, commit, file.Path), commit, Outlined(await Raw(file.Repository, commit, file.Path), file.Outline));
}

async Task<(Uri Location, string Revision, IReadOnlyList<OutlineSection> Sections)> FetchPackageFile(Origin.NuGetPackage package)
{
    var (version, repository, commit) = await Package(package.PackageId);
    return (Blob(repository, commit, package.Path), version, Outlined(await Raw(repository, commit, package.Path), package.Outline));
}

async Task<(Uri Location, string Revision, IReadOnlyList<OutlineSection> Sections)> FetchRustReference(Origin.RustReference reference)
{
    var (version, commit) = await Rust();
    const string repository = "rust-lang/reference";
    return (Blob(repository, commit, reference.Path), version, RustReferenceOutline.Read(await Raw(repository, commit, reference.Path)));
}

async Task<(Uri Location, string Revision, IReadOnlyList<OutlineSection> Sections)> FetchRustDoc(Origin.RustDoc doc)
{
    var (version, _) = await Rust();
    var location = new Uri($"https://doc.rust-lang.org/{version}/{doc.Path}");
    return (location, version, RustDocOutline.Read(await http.GetStringAsync(location)));
}

static IReadOnlyList<OutlineSection> Outlined(string text, Outline outline) =>
    outline switch
    {
        Outline.MarkdownHeadings => MarkdownOutline.Read(text),
        Outline.FSharpSignature => FSharpSignatureOutline.Read(text),
    };

static Uri Blob(string repository, string commit, string path) => new($"https://github.com/{repository}/blob/{commit}/{path}");

Task<string> Raw(string repository, string commit, string path) =>
    http.GetStringAsync(new Uri($"https://raw.githubusercontent.com/{repository}/{commit}/{path}"));

async Task<string> Commit(string repository, string branch)
{
    if (!commits.TryGetValue((repository, branch), out var commit))
    {
        commit = (await GitHub($"repos/{repository}/commits/{branch}", "application/vnd.github.sha")).Trim();
        commits[(repository, branch)] = commit;
    }

    return commit;
}

// 最新の安定版と、その版を build した repository と commit。repository は nuspec の注釈の URL の GitHub の owner/name
async Task<(string Version, string Repository, string Commit)> Package(string id)
{
    if (!packages.TryGetValue(id, out var package))
    {
        var lowered = id.ToLowerInvariant();
        using var index = JsonDocument.Parse(await http.GetStringAsync(new Uri($"https://api.nuget.org/v3-flatcontainer/{lowered}/index.json")));
        var version = index.RootElement.GetProperty("versions").EnumerateArray().Select(entry => entry.GetString()!).Last(entry => !entry.Contains('-'));
        var nuspec = XDocument.Parse(await http.GetStringAsync(new Uri($"https://api.nuget.org/v3-flatcontainer/{lowered}/{version}/{lowered}.nuspec")));
        var annotation = nuspec.Descendants().Single(element => element.Name.LocalName == "repository");
        var repository = new Uri((string)annotation.Attribute("url")!).AbsolutePath.Trim('/');
        package = (version, repository.EndsWith(".git", StringComparison.Ordinal) ? repository[..^4] : repository, (string)annotation.Attribute("commit")!);
        packages[id] = package;
    }

    return package;
}

// Rust の最新の安定版と、その版の tag が submodule として指す Rust reference の commit
async Task<(string Version, string ReferenceCommit)> Rust()
{
    if (rust is not { } found)
    {
        using var release = JsonDocument.Parse(await GitHub($"repos/{RustRepository}/releases/latest", "application/vnd.github+json"));
        var version = release.RootElement.GetProperty("tag_name").GetString()!;
        using var submodule = JsonDocument.Parse(await GitHub($"repos/{RustRepository}/contents/{RustReferenceSubmodule}?ref={version}", "application/vnd.github+json"));
        found = (version, submodule.RootElement.GetProperty("sha").GetString()!);
        rust = found;
    }

    return found;
}

async Task<string> GitHub(string path, string accept)
{
    using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"https://api.github.com/{path}"));
    request.Headers.Accept.ParseAdd(accept);
    using var response = await http.SendAsync(request);
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadAsStringAsync();
}

static string EntryFile([CallerFilePath] string path = "") => path;
