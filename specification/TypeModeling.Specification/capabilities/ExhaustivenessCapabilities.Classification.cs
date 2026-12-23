using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>利用者が定義する分類の能力</summary>
public static partial class ExhaustivenessCapabilities
{
    /// <summary>利用者が定義する分類の pattern</summary>
    public static readonly Capability ActivePattern = new("Exhaustiveness.ActivePattern")
    {
        Group = Group.Exhaustiveness,
        Aspect = Aspect.Matching,
        References =
        [
            new(FSharpSources.ActivePatterns, "active-patterns"),
            new(FSharpSources.ActivePatterns, "syntax"),
            new(FSharpSources.ActivePatterns, "remarks"),
            new(FSharpSources.ActivePatterns, "partial-active-patterns"),
            new(FSharpSources.ActivePatterns, "parameterized-active-patterns"),
            new(FSharpSources.ActivePatterns, "return-type-for-partial-active-patterns"),
            new(FSharpSources.ActivePatterns, "struct-representations-for-partial-active-patterns"),
            new(FSharpSources.ActivePatterns, "null-active-patterns"),
        ],
        Semantics =
            "利用者が定義する分類の関数を pattern として使い、値を名前付きの case に分ける。全体の分類は網羅を判定でき、部分の分類は合わない値を持ち、引数付きの分類は照合の時に引数を受け取る。",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                Classifier,
                "pattern の中に分類の関数を書けない。照合の前に関数を呼び、返した閉じた型か Option の値を照合するので、入れ子の成分の位置では分類できない。",
                "C# は利用者が定義する pattern を持たない。"
            )
            {
                EnforcedBy =
                [
                    Diagnostics.ExhaustiveStatementMissesCase,
                    Diagnostics.ClosedSwitchNotExhaustive,
                    Diagnostics.ClosedEnumUnnamedValue,
                ],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    private static Form Classifier =>
        new(
            "ClassifierFunction",
            "Classify(n) switch { Parity.Even => …, Parity.Odd => … }(分類の関数は [Closed] enum、閉じた型、Option を返す。7.3 は switch 文)",
            CSharp73
        );
}
