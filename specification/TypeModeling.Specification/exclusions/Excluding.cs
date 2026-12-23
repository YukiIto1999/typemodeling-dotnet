namespace TypeModeling.Specification;

/// <summary>除外の一覧の書き方</summary>
internal static class Excluding
{
    /// <summary>同じ文書の節の同じ類と理由での除外</summary>
    /// <param name="source">文書</param>
    /// <param name="kind">理由の類</param>
    /// <param name="reason">その類に当たる具体</param>
    /// <param name="anchors">節の anchor</param>
    /// <returns>除外</returns>
    internal static IEnumerable<Exclusion> Sections(
        Source source,
        ExclusionKind kind,
        string reason,
        params string[] anchors
    ) => anchors.Select(anchor => new Exclusion(new SectionRef(source, anchor), kind, reason));
}
