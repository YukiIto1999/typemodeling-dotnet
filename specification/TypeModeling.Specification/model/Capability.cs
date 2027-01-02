using TypeModeling.Domain;

namespace TypeModeling.Specification;

/// <summary>TypeModeling が利用者に約束する一つの能力</summary>
/// <remarks>
/// 意味: 参照の仕様(C# 15・C# 16 の提案・F#・Rust)の意味を一度だけ書いたもの
/// 各帯の形: その意味の符号化
/// 帯: <see cref="SupportRange"/> の言語の版と実行時の全ての組の隙間も重なりも無い被覆
/// </remarks>
/// <param name="Id">能力の名前
/// 「群.置き場の field の名前」の形
/// 置き場: 群ごとの static class「{群}Capabilities」</param>
public sealed record Capability(string Id)
{
    /// <summary>能力の群</summary>
    public required Group Group { get; init; }

    /// <summary>能力が扱う側面</summary>
    public required Aspect Aspect { get; init; }

    /// <summary>意味の出所の節
    /// 空のときの <see cref="LibraryRationale"/> の必須</summary>
    public IReadOnlyList<SectionRef> References { get; init; } = [];

    /// <summary>参照の仕様を持たないライブラリ独自の能力である理由</summary>
    public string? LibraryRationale { get; init; }

    /// <summary>能力の意味の一文</summary>
    public required string Semantics { get; init; }

    /// <summary>言語の版と実行時の組ごとの提供の仕方</summary>
    public required IReadOnlyList<Band> Bands { get; init; }

    /// <summary>形が変わる帯の境界ごとの移行</summary>
    public IReadOnlyList<Migration> Migrations { get; init; } = [];

    /// <summary>撤去した形
    /// 位置を示す Error の診断と移行の code fix を持つ形</summary>
    public IReadOnlyList<RetiredForm> RetiredForms { get; init; } = [];

    /// <summary>能力の診断を直す code fix(移行の code fix は対象外)</summary>
    public IReadOnlyList<CodeFixSpec> CodeFixes { get; init; } = [];

    /// <summary>対応の範囲より後の言語の版で予定される形</summary>
    public PlannedForm? Planned { get; init; }

    /// <summary>能力を確かめる検査の種類</summary>
    public required IReadOnlyList<Verification> Verifications { get; init; }
}

/// <summary>言語の版の範囲と実行時の集合に対する提供の仕方</summary>
/// <param name="From">範囲の最初の言語の版</param>
/// <param name="To">範囲の最後の言語の版(この版を含む範囲)</param>
/// <param name="Provision">提供の仕方</param>
public sealed record Band(LanguageVersion From, LanguageVersion To, Provision Provision)
{
    /// <summary>帯が当たる実行時</summary>
    public IReadOnlyList<Runtime> Runtimes { get; init; } = SupportRange.Runtimes;

    /// <summary>帯が言語の版と実行時の組を覆うか</summary>
    /// <param name="version">言語の版</param>
    /// <param name="runtime">実行時</param>
    /// <returns>覆うなら true</returns>
    public bool Covers(LanguageVersion version, Runtime runtime) =>
        From <= version && version <= To && Runtimes.Contains(runtime);
}

/// <summary>利用者が書く形</summary>
/// <param name="Id">能力の中で一意の形の名前</param>
/// <param name="Example">代表の書き方</param>
/// <param name="Requires">書くのに要る最も古い言語の版</param>
public sealed record Form(string Id, string Example, LanguageVersion Requires);

/// <summary>帯の提供の仕方</summary>
[Closed]
public abstract record Provision
{
    private Provision() { }

    /// <summary>言語による提供</summary>
    /// <param name="Form">言語の形</param>
    public sealed record ByLanguage(Form Form) : Provision;

    /// <summary>ライブラリによる参照の意味と同じ意味での提供</summary>
    /// <param name="Form">ライブラリの形</param>
    public sealed record ByLibrary(Form Form) : Provision
    {
        /// <summary>意味を守る診断</summary>
        public IReadOnlyList<DiagnosticSpec> EnforcedBy { get; init; } = [];
    }

    /// <summary>参照の意味と違う形と意味での代わりの提供</summary>
    /// <param name="Form">代わりの形</param>
    /// <param name="Difference">参照の意味との差</param>
    /// <param name="Reason">同じ意味で提供できない理由</param>
    public sealed record ByAlternative(Form Form, string Difference, string Reason) : Provision
    {
        /// <summary>意味を守る診断</summary>
        public IReadOnlyList<DiagnosticSpec> EnforcedBy { get; init; } = [];
    }

    /// <summary>提供の不可能</summary>
    /// <param name="Reason">提供できない理由</param>
    /// <param name="Detection">利用者が書いた形の扱い</param>
    public sealed record Impossible(string Reason, Detection Detection) : Provision;
}

/// <summary>提供できない帯で利用者が書こうとした形の扱い</summary>
[Closed]
public abstract record Detection
{
    private Detection() { }

    /// <summary>利用者の書こうとした形へのコンパイラの error</summary>
    /// <param name="Attempted">利用者が書こうとした形
    /// corpus によるその節のこの帯での compile と拒否の確認</param>
    /// <param name="DiagnosticIds">
    /// 拒否の error の ID
    /// 対応のコンパイラごとに違う ID のためのどれか一つが出たときの拒否の扱い
    /// </param>
    public sealed record RejectedByCompiler(Form Attempted, IReadOnlyList<string> DiagnosticIds)
        : Detection;

    /// <summary>書けるが意味の違う形のライブラリの診断による報告</summary>
    /// <param name="Attempted">利用者が書こうとした形
    /// corpus によるその節のこの帯での compile と報告の確認</param>
    /// <param name="Diagnostic">報告する診断</param>
    public sealed record ReportedBy(Form Attempted, DiagnosticSpec Diagnostic) : Detection;

    /// <summary>その帯の言語に書く形が無いこと</summary>
    /// <param name="Explanation">形が無いことの説明</param>
    public sealed record Unwritable(string Explanation) : Detection;
}

/// <summary>帯の境界で形を移す書き換え</summary>
/// <param name="From">移す前の形</param>
/// <param name="To">移した後の形</param>
/// <param name="Fix">書き換えを行う code fix</param>
public sealed record Migration(Form From, Form To, CodeFixSpec Fix)
{
    /// <summary>前の形のうち code fix が書き換えない書き方</summary>
    /// <remarks>corpus の case が「//@ no-migration {除外の ID}」でこの除外を名指して確かめること: 前の形の節に code fix の直す診断が出ないこと</remarks>
    public IReadOnlyList<MigrationExclusion> Exclusions { get; init; } = [];
}

/// <summary>移行の code fix が書き換えない前の形の書き方</summary>
/// <param name="Id">能力の中で一意の空白を含まない名前
/// corpus の case が名指す名前</param>
/// <param name="Reason">書き換えない理由
/// 書き換えると意味が変わることか書き換えなくても後の形と同じ意味であることの記述</param>
public sealed record MigrationExclusion(string Id, string Reason);

/// <summary>撤去した形</summary>
/// <remarks>generator による撤去した形からの生成の無さ
/// Error の診断による宣言の位置の表示
/// 移行の code fix による帯の形への書き換え</remarks>
/// <param name="Migration">撤去した形から帯の形への移行</param>
/// <param name="Diagnostic">撤去した形の宣言を示す Error の診断</param>
/// <param name="Removed">形を撤去した版</param>
public sealed record RetiredForm(Migration Migration, DiagnosticSpec Diagnostic, string Removed);

/// <summary>対応の範囲より後の言語の版で予定される形</summary>
/// <param name="Form">予定の形</param>
/// <param name="Version">予定の言語の版</param>
/// <param name="Status">予定の確度と移行を用意しない理由</param>
public sealed record PlannedForm(Form Form, LanguageVersion Version, string Status);
