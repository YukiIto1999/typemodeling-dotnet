namespace TypeModeling.Specification;

/// <summary>意味の出所の文書</summary>
/// <remarks>節の一覧は references/{Id}.sections に、取得した版で置く</remarks>
/// <param name="Id">文書の名前。節の一覧のファイルの名前</param>
/// <param name="Title">文書の表題</param>
/// <param name="Location">取得した場所</param>
/// <param name="Revision">取得した版(commit か日付)</param>
public sealed record Source(string Id, string Title, Uri Location, string Revision);

/// <summary>文書の節</summary>
/// <param name="Source">文書</param>
/// <param name="Anchor">節の一覧の anchor</param>
public sealed record SectionRef(Source Source, string Anchor);

/// <summary>どの能力にも写さない節と、その理由</summary>
/// <param name="Section">節</param>
/// <param name="Reason">写さない理由</param>
public sealed record Exclusion(SectionRef Section, string Reason);
