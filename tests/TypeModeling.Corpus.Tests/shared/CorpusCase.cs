using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>期待する診断</summary>
/// <param name="Id">診断の ID。言語に対応の診断がある TYPMOD は言語の ID で書く</param>
/// <param name="Label">診断の開始行の行末に書いた「// #label」の label</param>
/// <param name="NullableOnly">nullable の文脈が有効な版(C# 8 以上)でだけ期待するか</param>
internal sealed record Expectation(string Id, string Label, bool NullableOnly)
{
    /// <summary>比べるときの表記</summary>
    public string Display => $"{Id} #{Label}";
}

/// <summary>case の中の一つの形の節</summary>
/// <param name="FormId">形の ID</param>
/// <param name="From">節を使う最も古い言語の版。同じ形の節が複数あれば、セルの版以下で最も新しい節を使う</param>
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

    /// <summary>前と後の形の節を両方持つ移行を、code fix が直すか</summary>
    /// <remarks>
    /// 「//@ no-migration {理由}」の case は false で、前の形の節に code fix が直す診断が出ないことを確かめる。
    /// 前の形の節が code fix の直さない書き方(error を含む書き方など)を確かめる case に書く
    /// </remarks>
    public bool Migrates { get; init; } = true;

    /// <summary>case が書ける最も古い言語の版。これより古い版のセルを作らない</summary>
    public LanguageVersion Requires { get; init; } = SupportRange.LanguageVersions[0];

    /// <summary>全ての形の前に置く source</summary>
    public required string Shared { get; init; }

    /// <summary>形の節</summary>
    public required IReadOnlyList<FormSection> Sections { get; init; }

    /// <summary>言語の版で使う形の節</summary>
    /// <param name="formId">形の ID</param>
    /// <param name="version">セルの言語の版</param>
    /// <returns>版以下で最も新しい節。無ければ null</returns>
    public FormSection? SectionFor(string formId, LanguageVersion version) =>
        Sections.Where(section => section.FormId == formId && section.From <= version).MaxBy(section => section.From);

    /// <summary>形の節の期待の診断</summary>
    /// <param name="section">形の節</param>
    /// <param name="version">セルの言語の版</param>
    /// <returns>版で期待する診断</returns>
    public IReadOnlyList<Expectation> ExpectationsFor(FormSection section, LanguageVersion version) =>
        [.. (section.Overrides ? section.Expectations : Expectations).Where(expectation => !expectation.NullableOnly || version >= LanguageVersion.CSharp8)];

    /// <summary>形の節の Probe.Run の期待の戻り値</summary>
    /// <param name="section">形の節</param>
    /// <returns>期待の戻り値。null なら実行しない</returns>
    public string? PrintsFor(FormSection section) => section.Overrides ? section.Prints : Prints;
}
