namespace TypeModeling.Specification;

/// <summary>仕様に抜け漏れと矛盾が無いことの規則
/// 能力の意味と提供の仕方の説明の規則</summary>
public static partial class CompletenessRules
{
    /// <summary>参照の意味からの差・提供できない理由・意味の一文・ライブラリ独自の理由の空でないこと</summary>
    /// <param name="model">仕様</param>
    /// <returns>違反</returns>
    public static IEnumerable<Violation> DeviationsExplainThemselves(SpecificationModel model)
    {
        foreach (var capability in model.Capabilities.Select(entry => entry.Value))
        {
            foreach (var missing in MissingExplanations(capability))
            {
                yield return new(nameof(DeviationsExplainThemselves), capability.Id, missing);
            }
        }
    }

    private static IEnumerable<string> MissingExplanations(Capability capability)
    {
        if (string.IsNullOrWhiteSpace(capability.Semantics))
        {
            yield return "意味の一文が無い";
        }

        if (
            capability.References.Count
            == 0
            == string.IsNullOrWhiteSpace(capability.LibraryRationale)
        )
        {
            yield return "参照の節か、ライブラリ独自の理由の、どちらか一方だけを書く";
        }

        foreach (var band in capability.Bands)
        {
            var missing = band.Provision switch
            {
                Provision.ByAlternative alternative
                    when Blank(alternative.Difference) || Blank(alternative.Reason) =>
                    "代わりの形の差か理由が無い",
                Provision.Impossible impossible when Blank(impossible.Reason) =>
                    "提供できない理由が無い",
                Provision.Impossible { Detection: Detection.Unwritable unwritable }
                    when Blank(unwritable.Explanation) => "書く形が無いことの説明が無い",
                Provision.Impossible { Detection: Detection.RejectedByCompiler rejected }
                    when rejected.DiagnosticIds.Count == 0
                        || !rejected.DiagnosticIds.All(IsCompilerDiagnosticId) =>
                    $"コンパイラの診断の ID [{string.Join(", ", rejected.DiagnosticIds)}] が無いか、CS と 4 桁の数字でないものがある",
                Provision.ByLanguage
                or Provision.ByLibrary
                or Provision.ByAlternative
                or Provision.Impossible
                {
                    Detection: Detection.Unwritable
                        or Detection.RejectedByCompiler
                        or Detection.ReportedBy
                } => null,
            };
            if (missing is not null)
            {
                yield return $"{band.From}〜{band.To}: {missing}";
            }
        }
    }

    private static bool IsCompilerDiagnosticId(string id) =>
        id.Length == 6
        && id.StartsWith("CS", StringComparison.Ordinal)
        && id[2..].All(char.IsAsciiDigit);
}
