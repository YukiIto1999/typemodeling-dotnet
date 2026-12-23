using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>セルで確かめること</summary>
internal abstract record CellExpectation
{
    private CellExpectation() { }

    /// <summary>
    /// 参照の意味と同じ結果
    /// 診断の (ID, label) の多重集合と Probe.Run の戻り値
    /// </summary>
    /// <param name="Diagnostics">期待の診断</param>
    /// <param name="Prints">
    /// Probe.Run の期待の戻り値
    /// null のときの実行しない扱い
    /// 期待の診断に error があっても実行する値
    /// </param>
    /// <param name="Allowed">
    /// 期待に無くても error でなければ出てよい TypeModeling の診断の ID
    /// 仕様のモデルから導く集合
    /// セルの版と実行時で後の形を提供する移行の code fix が直す診断とその版と実行時を覆う提供できない帯の検出の診断
    /// </param>
    public sealed record Semantics(
        IReadOnlyList<Expectation> Diagnostics,
        string? Prints,
        IReadOnlySet<string> Allowed
    ) : CellExpectation;

    /// <summary>
    /// コンパイラによる試行の形の拒否
    /// ID のどれかの error が出たときの合格
    /// </summary>
    /// <param name="Ids">拒否の error の ID</param>
    public sealed record Rejected(IReadOnlyList<string> Ids) : CellExpectation;

    /// <summary>ライブラリの診断による試行の形の報告</summary>
    /// <param name="Id">報告する診断の ID</param>
    public sealed record Reported(string Id) : CellExpectation;

    /// <summary>
    /// 差分の oracle
    /// 言語が提供する形の net11.0 の framework だけを参照し TypeModeling の generator・analyzer・suppressor なしの compile
    /// 実コンパイラの言語の診断(CS)と Probe.Run の戻り値が case の期待と同じ
    /// </summary>
    /// <param name="Expected">case の期待のうち言語の診断だけのもの</param>
    public sealed record Reference(Semantics Expected) : CellExpectation;

    /// <summary>
    /// 移行の連鎖
    /// 節の source への段ごとのその段の版での診断が尽きるまでの code fix の適用と出力の次の段への受け渡し
    /// 最後の段の版から host のコンパイラが受け付ける最も新しい版までの各版で compile した結果と最後の形の期待の一致
    /// </summary>
    /// <param name="Steps">移行の段</param>
    /// <param name="Finals">
    /// 最後の段の版から host のコンパイラが受け付ける最も新しい版までの版ごとの最後の形の期待
    /// 最後の段が除外の移行のときの空
    /// 理由: 移行の出力の上位の版での意味の保持(前方互換)の確認
    /// </param>
    public sealed record Chain(IReadOnlyList<ChainStep> Steps, IReadOnlyList<ChainFinal> Finals)
        : CellExpectation;
}

/// <summary>移行の連鎖の出力を compile する一つの版での期待</summary>
/// <param name="Version">言語の版</param>
/// <param name="Expected">その版と連鎖の実行時での最後の形の期待</param>
internal sealed record ChainFinal(LanguageVersion Version, CellExpectation.Semantics Expected);

/// <summary>移行の連鎖の一つの段</summary>
/// <param name="Migration">移行</param>
/// <param name="Version">
/// code fix を適用する言語の版
/// 後の形を提供する最初の版
/// </param>
/// <param name="Excluded">
/// case が名指す除外の移行か
/// そのときの code fix が直す診断が出ないことの確認と連鎖の終わり
/// 理由: 除外の形の移行の無さとその先の段の無さ
/// 版を上げた意味を確かめる前方互換のセル
/// </param>
internal sealed record ChainStep(Migration Migration, LanguageVersion Version, bool Excluded);

/// <summary>
/// corpus の一つのセル
/// case の形の節の一つの言語の版と実行時での compile
/// </summary>
/// <param name="Key">
/// 台帳と照らす名前「corpus:{コンパイラ}:{能力}/{case}/{節}@{版}/{実行時}」
/// 節の形の最初の節での形の ID と同じ形の後の節での「{形の ID}~{版}」
/// 差分の oracle の末尾の「/oracle」
/// 移行の連鎖の節の「{節}&gt;{段の後の形}&gt;…」と最後の段の版の版
/// </param>
/// <param name="Case">case</param>
/// <param name="Section">
/// 使う形の節
/// 移行の連鎖での出発点の節
/// </param>
/// <param name="Version">言語の版</param>
/// <param name="Runtime">実行時</param>
/// <param name="Expected">確かめること</param>
internal sealed record Cell(
    string Key,
    CorpusCase Case,
    FormSection Section,
    LanguageVersion Version,
    Runtime Runtime,
    CellExpectation Expected
)
{
    /// <summary>nullable の文脈を有効にして compile するか</summary>
    /// <remarks>
    /// 既定でのセルの版が C# 8 以上か
    /// 前方互換と移行の連鎖のセルでの節を書いた版(<see cref="CorpusCells.Written"/>)が C# 8 以上か
    /// C# 8 より前に書いた節の上の版でも nullable の文脈を無効のままの確認
    /// 理由: 版を上げても変わらない project の nullable の設定
    /// </remarks>
    public bool Nullable { get; init; } = Version >= LanguageVersion.CSharp8;
}

/// <summary>仕様のモデルと case から作ったセルと case の書き誤り</summary>
/// <param name="Cells">セル</param>
/// <param name="Errors">
/// case の書き誤り
/// 台帳に載せられない誤り
/// </param>
internal sealed record CellPlan(IReadOnlyList<Cell> Cells, IReadOnlyList<string> Errors);
