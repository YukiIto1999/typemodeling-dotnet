using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>期待する診断</summary>
/// <param name="Id">
/// 診断の ID
/// 言語に対応の診断がある TYPMOD の言語の ID での記述
/// </param>
/// <param name="Label">診断の開始行の行末に書いた「// #label」の label</param>
/// <param name="NullableOnly">nullable の文脈が有効なセル(C# 8 以上で書いた節)でだけ期待するか</param>
internal sealed record Expectation(string Id, string Label, bool NullableOnly)
{
    /// <summary>比べるときの表記</summary>
    public string Display => $"{Id} #{Label}";
}

/// <summary>対の case の元の case との固有差の宣言</summary>
/// <param name="Item">
/// 差の項目
/// 共通の期待の診断の「{ID} #{label}」か Probe.Run の期待の戻り値の「prints」
/// </param>
/// <param name="Reason">差の理由</param>
internal sealed record Difference(string Item, string Reason);

/// <summary>case の中の一つの形の節</summary>
/// <param name="FormId">形の ID</param>
/// <param name="From">
/// 節を書ける最も古い言語の版
/// この版から上の全ての版での節の同じ意味の保持(前方互換)
/// 同じ形の複数の節のそれぞれのその版からの確認
/// 試行の形の検出に使うセルの版以下で最も新しい節
/// </param>
/// <param name="Text">節の本文</param>
internal sealed record FormSection(string FormId, LanguageVersion From, string Text)
{
    /// <summary>
    /// この節だけの期待の診断
    /// 形が全ての帯で参照と違う意味(ByAlternative)のときだけ書ける値
    /// </summary>
    public IReadOnlyList<Expectation> Expectations { get; init; } = [];

    /// <summary>
    /// この節だけの Probe.Run の期待の戻り値
    /// 書ける条件は <see cref="Expectations"/> と同じ
    /// </summary>
    public string? Prints { get; init; }

    /// <summary>
    /// セルが参照する別の assembly「Library」の source
    /// 参照しないときの null
    /// </summary>
    /// <remarks>
    /// 形の節に続く「//# library」の節
    /// セルと同じ版・実行時・generator・analyzer での compile
    /// </remarks>
    public string? Library { get; init; }

    /// <summary>節が case の共通の期待を置き換えるか</summary>
    public bool Overrides => Expectations.Count > 0 || Prints is not null;
}

/// <summary>
/// corpus の一つの case
/// 埋め込みの resource「cases/{群}/{能力の field}/{名前}.cs」
/// </summary>
/// <remarks>
/// 共通の期待の先頭の「//@」の行
/// 続く「//# shared」の節と「//# form {形の ID} [from {版}]」の節
/// 形の節の後に置く「//# library」の節
/// その形のセルでの節の source の別の assembly としての参照
/// セルの source は shared の節と形の節を連ねたもの
/// </remarks>
/// <param name="CapabilityId">case が確かめる能力の ID</param>
/// <param name="Name">能力の中で一意の case の名前</param>
internal sealed record CorpusCase(string CapabilityId, string Name)
{
    /// <summary>全ての形に共通の期待の診断</summary>
    public required IReadOnlyList<Expectation> Expectations { get; init; }

    /// <summary>
    /// 全ての形に共通の Probe.Run の期待の戻り値
    /// null のときの実行しない扱い
    /// </summary>
    public string? Prints { get; init; }

    /// <summary>既定で無効のうちこの case で有効にする診断の ID</summary>
    public required IReadOnlyList<string> Enabled { get; init; }

    /// <summary>
    /// case の前の形の節を code fix が書き換えない仕様の移行の除外の ID
    /// null のときの全ての移行の code fix による書き換え
    /// </summary>
    /// <remarks>
    /// 「//@ no-migration {除外の ID} [{説明}]」での記述
    /// 能力のどれかの移行に宣言した除外
    /// 移行の連鎖のその段での前の形の節に code fix が直す診断が出ないことの確認と source を変えない次の段への受け渡し
    /// </remarks>
    public string? Exclusion { get; init; }

    /// <summary>
    /// case が書ける最も古い言語の版
    /// これより古い版のセルを作らない下限
    /// </summary>
    public LanguageVersion Requires { get; init; } = SupportRange.LanguageVersions[0];

    /// <summary>全ての形の前に置く source</summary>
    public required string Shared { get; init; }

    /// <summary>
    /// 差分の oracle のセルで <see cref="Shared"/> の代わりに置く言語だけで書いた source
    /// null のときの <see cref="Shared"/> の配置
    /// </summary>
    /// <remarks>
    /// 「//# shared language」の節
    /// shared の節が TypeModeling の型や generator に頼る宣言を持ち言語の形の節がその宣言の言語の形(union 宣言など)と組んで意味を持つ case に書く節
    /// </remarks>
    public string? LanguageShared { get; init; }

    /// <summary>
    /// 元の case との期待の固有差
    /// 「{case}-on-language-{何か}」の対の case にだけ書ける宣言
    /// </summary>
    /// <remarks>
    /// 「//@ differs expect {ID} #{label} {理由}」と「//@ differs prints {理由}」での記述
    /// 照合: <see cref="CorpusPairs"/>
    /// </remarks>
    public IReadOnlyList<Difference> Differences { get; init; } = [];

    /// <summary>形の節</summary>
    public required IReadOnlyList<FormSection> Sections { get; init; }

    /// <summary>言語の版で使う形の節</summary>
    /// <param name="formId">形の ID</param>
    /// <param name="version">セルの言語の版</param>
    /// <returns>
    /// 版以下で最も新しい節
    /// 無いときの null
    /// </returns>
    public FormSection? SectionFor(string formId, LanguageVersion version) =>
        Sections
            .Where(section => section.FormId == formId && section.From <= version)
            .MaxBy(section => section.From);

    /// <summary>key に使う節の名前</summary>
    /// <param name="section">形の節</param>
    /// <returns>形の最初の節での形の ID と後の節での「{形の ID}~{版}」</returns>
    public string Label(FormSection section) =>
        ReferenceEquals(Sections.First(candidate => candidate.FormId == section.FormId), section)
            ? section.FormId
            : $"{section.FormId}~{section.From}";

    /// <summary>形の節の期待の診断</summary>
    /// <param name="section">
    /// 形の節
    /// null のときの case の共通の期待
    /// </param>
    /// <param name="nullable">セルが nullable の文脈を有効にするか</param>
    /// <returns>セルで期待する診断</returns>
    public IReadOnlyList<Expectation> ExpectationsFor(FormSection? section, bool nullable) =>
        [
            .. (section is { Overrides: true } ? section.Expectations : Expectations).Where(
                expectation => !expectation.NullableOnly || nullable
            ),
        ];

    /// <summary>形の節の Probe.Run の期待の戻り値</summary>
    /// <param name="section">
    /// 形の節
    /// null のときの case の共通の期待
    /// </param>
    /// <returns>
    /// 期待の戻り値
    /// null のときの実行しない扱い
    /// </returns>
    public string? PrintsFor(FormSection? section) =>
        section is { Overrides: true } ? section.Prints : Prints;
}
