using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>期待する診断</summary>
/// <param name="Id">診断の ID。言語に対応の診断がある TYPMOD は言語の ID で書く</param>
/// <param name="Label">診断の開始行の行末に書いた「// #label」の label</param>
/// <param name="NullableOnly">nullable の文脈が有効なセル(C# 8 以上で書いた節)でだけ期待するか</param>
internal sealed record Expectation(string Id, string Label, bool NullableOnly)
{
    /// <summary>比べるときの表記</summary>
    public string Display => $"{Id} #{Label}";
}

/// <summary>case の中の一つの形の節</summary>
/// <param name="FormId">形の ID</param>
/// <param name="From">
/// 節を書ける最も古い言語の版。節はこの版から上の全ての版で同じ意味を保つ(前方互換)。
/// 同じ形の節が複数あれば、それぞれをその版から確かめ、試行の形の検出にはセルの版以下で最も新しい節を使う
/// </param>
/// <param name="Text">節の本文</param>
internal sealed record FormSection(string FormId, LanguageVersion From, string Text)
{
    /// <summary>この節だけの期待の診断。形が全ての帯で参照と違う意味(ByAlternative)のときだけ書ける</summary>
    public IReadOnlyList<Expectation> Expectations { get; init; } = [];

    /// <summary>この節だけの Probe.Run の期待の戻り値。書ける条件は <see cref="Expectations"/> と同じ</summary>
    public string? Prints { get; init; }

    /// <summary>セルが参照する別の assembly「Library」の source。null なら参照しない</summary>
    /// <remarks>形の節に続く「//# library」の節。セルと同じ版、実行時、generator、analyzer で compile する</remarks>
    public string? Library { get; init; }

    /// <summary>節が case の共通の期待を置き換えるか</summary>
    public bool Overrides => Expectations.Count > 0 || Prints is not null;
}

/// <summary>corpus の一つの case。埋め込みの resource「cases/{群}/{能力の field}/{名前}.cs」</summary>
/// <remarks>
/// 先頭の「//@」の行が共通の期待で、「//# shared」の節と「//# form {形の ID} [from {版}]」の節が続く。
/// 形の節の後に「//# library」の節を置くと、その形のセルは節の source を別の assembly として参照する。
/// セルの source は shared の節と形の節を連ねたもの
/// </remarks>
/// <param name="CapabilityId">case が確かめる能力の ID</param>
/// <param name="Name">能力の中で一意の case の名前</param>
internal sealed record CorpusCase(string CapabilityId, string Name)
{
    /// <summary>全ての形に共通の期待の診断</summary>
    public required IReadOnlyList<Expectation> Expectations { get; init; }

    /// <summary>全ての形に共通の Probe.Run の期待の戻り値。null なら実行しない</summary>
    public string? Prints { get; init; }

    /// <summary>既定で無効のうち、この case で有効にする診断の ID</summary>
    public required IReadOnlyList<string> Enabled { get; init; }

    /// <summary>case の前の形の節を code fix が書き換えない、仕様の移行の除外の ID。null なら全ての移行を code fix が書き換える</summary>
    /// <remarks>
    /// 「//@ no-migration {除外の ID} [{説明}]」で書く。除外は能力のどれかの移行に宣言したもので、
    /// 移行の連鎖のその段では、前の形の節に code fix が直す診断が出ないことを確かめ、source を変えずに次の段へ渡す
    /// </remarks>
    public string? Exclusion { get; init; }

    /// <summary>case が書ける最も古い言語の版。これより古い版のセルを作らない</summary>
    public LanguageVersion Requires { get; init; } = SupportRange.LanguageVersions[0];

    /// <summary>全ての形の前に置く source</summary>
    public required string Shared { get; init; }

    /// <summary>差分の oracle のセルで <see cref="Shared"/> の代わりに置く、言語だけで書いた source。null なら <see cref="Shared"/> を置く</summary>
    /// <remarks>
    /// 「//# shared language」の節。shared の節が TypeModeling の型や generator に頼る宣言を持ち、
    /// 言語の形の節がその宣言の言語の形(union 宣言など)と組んで意味を持つ case に書く
    /// </remarks>
    public string? LanguageShared { get; init; }

    /// <summary>形の節</summary>
    public required IReadOnlyList<FormSection> Sections { get; init; }

    /// <summary>言語の版で使う形の節</summary>
    /// <param name="formId">形の ID</param>
    /// <param name="version">セルの言語の版</param>
    /// <returns>版以下で最も新しい節。無ければ null</returns>
    public FormSection? SectionFor(string formId, LanguageVersion version) =>
        Sections.Where(section => section.FormId == formId && section.From <= version).MaxBy(section => section.From);

    /// <summary>key に使う節の名前</summary>
    /// <param name="section">形の節</param>
    /// <returns>形の最初の節は形の ID、後の節は「{形の ID}~{版}」</returns>
    public string Label(FormSection section) =>
        ReferenceEquals(Sections.First(candidate => candidate.FormId == section.FormId), section) ? section.FormId : $"{section.FormId}~{section.From}";

    /// <summary>形の節の期待の診断</summary>
    /// <param name="section">形の節。null なら case の共通の期待</param>
    /// <param name="nullable">セルが nullable の文脈を有効にするか</param>
    /// <returns>セルで期待する診断</returns>
    public IReadOnlyList<Expectation> ExpectationsFor(FormSection? section, bool nullable) =>
        [.. (section is { Overrides: true } ? section.Expectations : Expectations).Where(expectation => !expectation.NullableOnly || nullable)];

    /// <summary>形の節の Probe.Run の期待の戻り値</summary>
    /// <param name="section">形の節。null なら case の共通の期待</param>
    /// <returns>期待の戻り値。null なら実行しない</returns>
    public string? PrintsFor(FormSection? section) => section is { Overrides: true } ? section.Prints : Prints;
}
