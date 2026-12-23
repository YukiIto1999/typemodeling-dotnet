using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>セルで確かめること</summary>
internal abstract record CellExpectation
{
    private CellExpectation() { }

    /// <summary>参照の意味と同じ結果。診断の (ID, label) の多重集合と、Probe.Run の戻り値</summary>
    /// <param name="Diagnostics">期待の診断</param>
    /// <param name="Prints">Probe.Run の期待の戻り値。null なら実行しない</param>
    /// <param name="Allowed">
    /// 期待に無くても error でなければ出てよい TypeModeling の診断の ID。仕様のモデルから導く。
    /// セルの版と実行時で後の形を提供する移行の code fix が直す診断、その版と実行時を覆う提供できない帯の検出の診断、廃止を予告中の形の節の予告の診断
    /// </param>
    public sealed record Semantics(IReadOnlyList<Expectation> Diagnostics, string? Prints, IReadOnlySet<string> Allowed) : CellExpectation;

    /// <summary>コンパイラが試行の形を拒否する。ID のどれかの error が出れば合格</summary>
    /// <param name="Ids">拒否の error の ID</param>
    public sealed record Rejected(IReadOnlyList<string> Ids) : CellExpectation;

    /// <summary>ライブラリの診断が試行の形を報告する</summary>
    /// <param name="Id">報告する診断の ID</param>
    public sealed record Reported(string Id) : CellExpectation;

    /// <summary>
    /// 差分の oracle。言語が提供する形を、net11.0 の framework だけを参照し TypeModeling の generator、analyzer、suppressor なしで compile し、
    /// 実コンパイラの言語の診断(CS)と Probe.Run の戻り値が case の期待と同じ
    /// </summary>
    /// <param name="Expected">case の期待のうち言語の診断だけのもの</param>
    public sealed record Reference(Semantics Expected) : CellExpectation;

    /// <summary>
    /// 移行の連鎖。節の source に、段ごとにその段の版で code fix を診断が尽きるまで適用し、出力を次の段へ渡し、
    /// 最後の段の版で compile した結果が、最後の形の期待と同じになる
    /// </summary>
    /// <param name="Steps">移行の段</param>
    /// <param name="Expected">最後の段の版と実行時での、最後の形の期待。最後の段が除外の移行なら null</param>
    public sealed record Chain(IReadOnlyList<ChainStep> Steps, Semantics? Expected) : CellExpectation;
}

/// <summary>移行の連鎖の一つの段</summary>
/// <param name="Migration">移行</param>
/// <param name="Version">code fix を適用する言語の版。後の形を提供する最初の版</param>
/// <param name="Excluded">
/// case が名指す除外の移行か。そのとき code fix が直す診断が出ないことを確かめて連鎖を終える。
/// 除外の形は移行しないので、その先の段は無く、版を上げた意味は前方互換のセルが確かめる
/// </param>
internal sealed record ChainStep(Migration Migration, LanguageVersion Version, bool Excluded);

/// <summary>corpus の一つのセル。case の形の節を一つの言語の版と実行時で compile する</summary>
/// <param name="Key">
/// 台帳と照らす名前「corpus:{コンパイラ}:{能力}/{case}/{節}@{版}/{実行時}」。節は形の最初の節が形の ID、同じ形の後の節が「{形の ID}~{版}」。
/// 差分の oracle は末尾に「/oracle」、移行の連鎖は節が「{節}&gt;{段の後の形}&gt;…」で、版は最後の段の版
/// </param>
/// <param name="Case">case</param>
/// <param name="Section">使う形の節。移行の連鎖は出発点の節</param>
/// <param name="Version">言語の版</param>
/// <param name="Runtime">実行時</param>
/// <param name="Expected">確かめること</param>
internal sealed record Cell(string Key, CorpusCase Case, FormSection Section, LanguageVersion Version, Runtime Runtime, CellExpectation Expected)
{
    /// <summary>nullable の文脈を有効にして compile するか</summary>
    /// <remarks>
    /// 既定はセルの版が C# 8 以上か。前方互換と移行の連鎖のセルは、節を書いた版(<see cref="CorpusCells.Written"/>)が C# 8 以上か。
    /// 版を上げても project の nullable の設定は変わらないので、C# 8 より前に書いた節は上の版でも nullable の文脈を無効のまま確かめる
    /// </remarks>
    public bool Nullable { get; init; } = Version >= LanguageVersion.CSharp8;
}

/// <summary>仕様のモデルと case から作ったセルと、case の書き誤り</summary>
/// <param name="Cells">セル</param>
/// <param name="Errors">case の書き誤り。台帳に載せられない</param>
internal sealed record CellPlan(IReadOnlyList<Cell> Cells, IReadOnlyList<string> Errors);
