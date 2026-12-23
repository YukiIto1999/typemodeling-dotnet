using TypeModeling.Domain;

namespace TypeModeling.Specification;

/// <summary>意味の出所の文書</summary>
/// <remarks>
/// 節の一覧の置き場: references/{Id}.sections と取得した場所と版
/// 一覧の書き手: <see cref="Origin"/> から取得する specification/refresh-references.cs
/// 手での書き換えの禁止
/// </remarks>
/// <param name="Id">文書の名前
/// 節の一覧のファイルの名前</param>
/// <param name="Title">文書の表題</param>
/// <param name="Origin">文書を取得する場所と節の取り出し方</param>
public sealed record Source(string Id, string Title, Origin Origin);

/// <summary>文書を取得する場所と節の取り出し方</summary>
[Closed]
public abstract record Origin
{
    private Origin() { }

    /// <summary>GitHub の repository の branch の先頭にある file
    /// 版: 取得した commit</summary>
    /// <remarks>出荷した版を branch が表す文書(言語の版ごとの提案の置き場・公開中の文書)の取得先</remarks>
    /// <param name="Repository">owner/name</param>
    /// <param name="Branch">追う branch</param>
    /// <param name="Path">repository の中の path</param>
    /// <param name="Outline">節の取り出し方</param>
    public sealed record GitHubFile(string Repository, string Branch, string Path, Outline Outline)
        : Origin;

    /// <summary>NuGet の package の最新の安定版を build した commit の file
    /// 版: package の版</summary>
    /// <remarks>commit の読み取り元: package の nuspec の repository の注釈</remarks>
    /// <param name="PackageId">package の ID</param>
    /// <param name="Path">package を build した repository の中の path</param>
    /// <param name="Outline">節の取り出し方</param>
    public sealed record NuGetPackage(string PackageId, string Path, Outline Outline) : Origin;

    /// <summary>Rust の最新の安定版が含む Rust reference の file
    /// 版: Rust の版</summary>
    /// <remarks>Rust reference の commit: rust-lang/rust の版の tag が submodule として指す commit
    /// 節の取り出し: <see cref="RustReferenceOutline"/> による rule の識別子から</remarks>
    /// <param name="Path">Rust reference の repository の中の path</param>
    public sealed record RustReference(string Path) : Origin;

    /// <summary>Rust の最新の安定版の rustdoc の page
    /// 版: Rust の版</summary>
    /// <remarks>節の取り出し: <see cref="RustDocOutline"/></remarks>
    /// <param name="Path">doc.rust-lang.org の版の下の path</param>
    public sealed record RustDoc(string Path) : Origin;
}

/// <summary>file から節を取り出す方法</summary>
[Closed]
public enum Outline
{
    /// <summary>Markdown の見出し
    /// 取り出し: <see cref="MarkdownOutline"/></summary>
    MarkdownHeadings,

    /// <summary>F# の signature file の module の値
    /// 取り出し: <see cref="FSharpSignatureOutline"/></summary>
    FSharpSignature,
}

/// <summary>文書から取り出した節</summary>
/// <param name="Anchor">文書の中で一意の節を指す anchor</param>
/// <param name="Title">節の表題</param>
public sealed record OutlineSection(string Anchor, string Title);

/// <summary>取得した版の文書の節の一覧</summary>
/// <remarks>
/// ファイルの中身: 「# location: URL」「# revision: 版」の注釈と「anchor TAB 表題」の行
/// 他の # で始まる行と空行の読み飛ばし
/// </remarks>
/// <param name="Location">取得した場所</param>
/// <param name="Revision">取得した版(commit か package や言語の版)</param>
/// <param name="Anchors">節の anchor
/// 文書の中の順</param>
public sealed record SectionList(Uri? Location, string? Revision, IReadOnlyList<string> Anchors)
{
    private const string LocationPrefix = "# location: ";
    private const string RevisionPrefix = "# revision: ";

    /// <summary>節の一覧のファイルの本文の読み取り</summary>
    /// <param name="text">本文</param>
    /// <returns>節の一覧
    /// 場所と版の注釈が無いときのその値の null</returns>
    public static SectionList Parse(string text)
    {
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        var location = Annotation(lines, LocationPrefix);
        return new(
            Uri.TryCreate(location, UriKind.Absolute, out var uri) ? uri : null,
            Annotation(lines, RevisionPrefix),
            [
                .. lines
                    .Where(line => line.Length > 0 && !line.StartsWith('#'))
                    .Select(line => line.Split('\t')[0]),
            ]
        );
    }

    /// <summary>節の一覧のファイルの本文の書き出し</summary>
    /// <param name="source">文書</param>
    /// <param name="location">取得した場所</param>
    /// <param name="revision">取得した版</param>
    /// <param name="sections">取り出した節</param>
    /// <returns>本文
    /// <see cref="Parse"/> で読める形</returns>
    public static string Format(
        Source source,
        Uri location,
        string revision,
        IEnumerable<OutlineSection> sections
    ) =>
        string.Concat([
            $"# {source.Title} の節の一覧。specification/refresh-references.cs が書き、手で書き換えない\n",
            $"{LocationPrefix}{location}\n",
            $"{RevisionPrefix}{revision}\n",
            .. sections.Select(section =>
                $"{section.Anchor}\t{section.Title.Replace('\t', ' ')}\n"
            ),
        ]);

    private static string? Annotation(string[] lines, string prefix) =>
        lines
            .Where(line => line.StartsWith(prefix, StringComparison.Ordinal))
            .Select(line => line[prefix.Length..].Trim())
            .FirstOrDefault();
}

/// <summary>文書の節</summary>
/// <param name="Source">文書</param>
/// <param name="Anchor">節の一覧の anchor</param>
public sealed record SectionRef(Source Source, string Anchor);

/// <summary>どの能力にも写さない節とその理由</summary>
/// <param name="Section">節</param>
/// <param name="Kind">写さない理由の類</param>
/// <param name="Reason">その類に当たる具体(C# の機能と版・代わりの書き方など)</param>
public sealed record Exclusion(SectionRef Section, ExclusionKind Kind, string Reason);

/// <summary>節を能力に写さない理由の類</summary>
/// <remarks>TypeModeling がどれかの組で何かをする節(提供・強制・代替・検出付きの不可能)の扱い: どの類にも当たらない能力への写し</remarks>
[Closed]
public enum ExclusionKind
{
    /// <summary>規範でない節
    /// 動機・欠点・代案・未決の問い・関連の参照の見出し</summary>
    NotNormative,

    /// <summary>C# の言語がそのまま同じ意味を与え TypeModeling の型の中でも C# の規則のままで TypeModeling が何もしない節</summary>
    GivenByCSharp,

    /// <summary>型のモデル化でない概念と規則
    /// 所有・借用・unsafe・pointer・overflow・数値の変換・評価の順・変数の scope・edition の差・診断の文言を調える属性など</summary>
    NotTypeModeling,

    /// <summary>意図して与えない節
    /// Reason に書く理由と代わりに書くもの</summary>
    Declined,
}
