namespace TypeModeling.Specification;

/// <summary>能力の帯を組み立てる手段</summary>
internal static class Spans
{
    /// <summary>対応の範囲の全ての組を一つの提供で覆う帯</summary>
    /// <param name="provision">提供の仕方</param>
    /// <returns>帯の列</returns>
    internal static Band[] Everywhere(Provision provision) => [new(SupportRange.LanguageVersions[0], SupportRange.LanguageVersions[^1], provision)];

    /// <summary>言語の版の範囲を、全ての実行時で一つの提供で覆う帯</summary>
    /// <param name="from">最初の言語の版</param>
    /// <param name="to">最後の言語の版(含む)</param>
    /// <param name="provision">提供の仕方</param>
    /// <returns>帯</returns>
    internal static Band Between(LanguageVersion from, LanguageVersion to, Provision provision) => new(from, to, provision);

    /// <summary>
    /// 言語に構文が無いので提供できない、版ごとの帯。
    /// 利用者が書こうとした形は、その版のコンパイラが「その版では使えない機能」の error にする
    /// </summary>
    /// <param name="from">最初の言語の版</param>
    /// <param name="before">構文が入る言語の版。この版は含まない</param>
    /// <param name="attempted">利用者が書こうとする形。構文が入る版の帯の形</param>
    /// <param name="reason">提供できない理由。どの構文が無いか</param>
    /// <returns>帯の列</returns>
    internal static IEnumerable<Band> LanguageLacks(LanguageVersion from, LanguageVersion before, Form attempted, string reason) =>
        SupportRange
            .LanguageVersions.Where(version => from <= version && version < before)
            .Select(version => new Band(
                version,
                version,
                new Provision.Impossible(reason, new Detection.RejectedByCompiler(attempted, [FeatureUnavailable(version)]))
            ));

    /// <summary>その言語の版では使えない機能を使ったときのコンパイラの error の ID</summary>
    /// <param name="version">言語の版</param>
    /// <returns>診断の ID</returns>
    /// <remarks>9、10、11、12、13、14 は Roslyn 5.12 の試作で、7.3 と 8 は Roslyn の ErrorCode で確かめた</remarks>
    internal static string FeatureUnavailable(LanguageVersion version) =>
        version switch
        {
            LanguageVersion.CSharp73 => "CS8370",
            LanguageVersion.CSharp8 => "CS8400",
            LanguageVersion.CSharp9 => "CS8773",
            LanguageVersion.CSharp10 => "CS8936",
            LanguageVersion.CSharp11 => "CS9058",
            LanguageVersion.CSharp12 => "CS9202",
            LanguageVersion.CSharp13 => "CS9260",
            LanguageVersion.CSharp14 => "CS9327",
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, "対応の範囲の最新の版より前の版だけを扱う"),
        };
}
