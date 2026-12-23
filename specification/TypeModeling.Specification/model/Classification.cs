using TypeModeling.Domain;

namespace TypeModeling.Specification;

/// <summary>能力の群
/// 実装と検査の単位</summary>
[Closed]
public enum Group
{
    /// <summary>網羅と到達の判定の核
    /// 全ての閉じた型と union に共通する能力</summary>
    Exhaustiveness,

    /// <summary>union(C# 15)</summary>
    Union,

    /// <summary>閉じた class(C# 15)</summary>
    ClosedClass,

    /// <summary>閉じた enum(C# 16 の提案)</summary>
    ClosedEnum,

    /// <summary>Result と組み合わせ子</summary>
    Result,

    /// <summary>Option と組み合わせ子</summary>
    Option,

    /// <summary>空でない列</summary>
    NonEmptyList,

    /// <summary>検証付きの値オブジェクト</summary>
    ValueObject,

    /// <summary>Unit と Never</summary>
    UnitAndNever,

    /// <summary>捨ててはならない値</summary>
    MustUse,

    /// <summary>代数的データ型の不変性・等価・順序</summary>
    DataTypeShape,

    /// <summary>直列化</summary>
    Serialization,

    /// <summary>分析が欠けず弱められないことの保証</summary>
    AnalysisIntegrity,

    /// <summary>アーキテクチャのテストの支援</summary>
    Testing,
}

/// <summary>能力が扱う側面</summary>
[Closed]
public enum Aspect
{
    /// <summary>型の宣言</summary>
    Declaration,

    /// <summary>宣言の形の制約とその違反の診断</summary>
    DeclarationConstraint,

    /// <summary>値の構築と型の変換</summary>
    ConstructionAndConversion,

    /// <summary>パターンによる照合</summary>
    Matching,

    /// <summary>網羅と到達の判定</summary>
    ExhaustivenessAndReachability,

    /// <summary>null の扱い</summary>
    Nullability,

    /// <summary>実行時の振る舞い</summary>
    RuntimeBehavior,

    /// <summary>ライブラリの API</summary>
    Api,

    /// <summary>分析の取り付けと設定</summary>
    Analysis,
}

/// <summary>能力を確かめる検査の種類とそれを持つテストの project</summary>
[Closed]
public enum Verification
{
    /// <summary>
    /// 帯ごとの corpus の対応する全ての言語の版とコンパイラでの build
    /// C# 15 の実コンパイラの判定との比較
    /// 持ち手: tests/TypeModeling.Corpus.Tests の Roslyn ごとの host
    /// </summary>
    Corpus,

    /// <summary>実行時の法則の生成した入力での確認
    /// 持つ project: TypeModeling.Tests</summary>
    RuntimeLaws,

    /// <summary>MSBuild の取り込みと設定の実際の build での確認
    /// 持つ project: TypeModeling.Analysis.Tests</summary>
    BuildIntegration,

    /// <summary>アーキテクチャのテストの支援の確認
    /// 持つ project: TypeModeling.Testing.Tests</summary>
    TestingSupport,
}
