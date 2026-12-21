namespace TypeModeling.Specification;

/// <summary>意味の出所の文書</summary>
/// <remarks>節の一覧は references/{Id}.sections に、取得した場所と版を添えて置く</remarks>
/// <param name="Id">文書の名前。節の一覧のファイルの名前</param>
/// <param name="Title">文書の表題</param>
public sealed record Source(string Id, string Title);

/// <summary>取得した版の文書の節の一覧</summary>
/// <remarks>
/// ファイルは「# location: URL」「# revision: 版」の注釈と、「anchor TAB 表題」の行からなる。
/// 他の # で始まる行と空行は読まない
/// </remarks>
/// <param name="Location">取得した場所</param>
/// <param name="Revision">取得した版(commit)</param>
/// <param name="Anchors">節の anchor。文書の中の順</param>
public sealed record SectionList(Uri? Location, string? Revision, IReadOnlyList<string> Anchors)
{
    private const string LocationPrefix = "# location: ";
    private const string RevisionPrefix = "# revision: ";

    /// <summary>節の一覧のファイルの本文を読む</summary>
    /// <param name="text">本文</param>
    /// <returns>節の一覧。場所と版の注釈が無ければ、その値は null</returns>
    public static SectionList Parse(string text)
    {
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        var location = Annotation(lines, LocationPrefix);
        return new(
            Uri.TryCreate(location, UriKind.Absolute, out var uri) ? uri : null,
            Annotation(lines, RevisionPrefix),
            [.. lines.Where(line => line.Length > 0 && !line.StartsWith('#')).Select(line => line.Split('\t')[0])]
        );
    }

    private static string? Annotation(string[] lines, string prefix) =>
        lines.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).Select(line => line[prefix.Length..].Trim()).FirstOrDefault();
}

/// <summary>文書の節</summary>
/// <param name="Source">文書</param>
/// <param name="Anchor">節の一覧の anchor</param>
public sealed record SectionRef(Source Source, string Anchor);

/// <summary>どの能力にも写さない節と、その理由</summary>
/// <param name="Section">節</param>
/// <param name="Reason">写さない理由</param>
public sealed record Exclusion(SectionRef Section, string Reason);
