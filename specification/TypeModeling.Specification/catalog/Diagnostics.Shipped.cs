namespace TypeModeling.Specification;

/// <summary>TypeModeling の診断の一覧
/// 出荷済みと廃止済みの診断</summary>
public static partial class Diagnostics
{
    /// <summary>TYPMOD001
    /// C# 15 が switch 文を制限しないための 0.3.0 での廃止</summary>
    public static readonly DiagnosticSpec CatchAllSwitchStatement = Analyzer("TYPMOD001", "閉じた型の case を判別する switch 文の禁止", DiagnosticLevel.Warning) with
    {
        Lifecycle = new Lifecycle.Removed("0.3.0"),
    };

    /// <summary>TYPMOD002</summary>
    public static readonly DiagnosticSpec ValueObjectParseSignature = Shipped("TYPMOD002", "値オブジェクトの Parse の欠落と署名の不適合の禁止", "0.1.0");

    /// <summary>TYPMOD003</summary>
    public static readonly DiagnosticSpec ClosedClassNotAbstract = Shipped("TYPMOD003", "abstract でない閉じた class の禁止", "0.3.0");

    /// <summary>TYPMOD004</summary>
    public static readonly DiagnosticSpec ClosedClassDerivedAcrossAssemblies = Shipped("TYPMOD004", "別の assembly の閉じた class からの直接の派生の禁止", "0.3.0", "CS9382");

    /// <summary>TYPMOD005</summary>
    public static readonly DiagnosticSpec ClosedClassUnreferencedTypeParameter = Shipped("TYPMOD005", "閉じた基底型が参照しない派生の型引数の禁止", "0.3.0", "CS9383");

    /// <summary>TYPMOD006</summary>
    public static readonly DiagnosticSpec UnreachableArm = Shipped("TYPMOD006", "閉じた型の網羅で到達できない arm の禁止", "0.3.0", "CS8510");

    /// <summary>TYPMOD007</summary>
    public static readonly DiagnosticSpec UnionDeclarationNotStruct = Shipped("TYPMOD007", "struct でない union 宣言の形の禁止", "0.3.0");

    /// <summary>TYPMOD008</summary>
    public static readonly DiagnosticSpec UnionDeclarationInstanceState = Shipped("TYPMOD008", "union 宣言の形の instance の状態の禁止", "0.3.0", "CS9373");

    /// <summary>TYPMOD009</summary>
    public static readonly DiagnosticSpec UnionDeclarationPublicConstructor = Shipped("TYPMOD009", "union 宣言の形の case でない引数一つの公開コンストラクタの禁止", "0.3.0", "CS9374");

    /// <summary>TYPMOD010</summary>
    public static readonly DiagnosticSpec UnionDeclarationConstructorWithoutThis = Shipped("TYPMOD010", "union 宣言の形の this 初期化子の無いコンストラクタの禁止", "0.3.0", "CS9375");

    /// <summary>TYPMOD011</summary>
    public static readonly DiagnosticSpec UnionDeclarationMemberProvider = Shipped("TYPMOD011", "union 宣言の形の union member provider の禁止", "0.3.0", "CS9387");

    /// <summary>TYPMOD012</summary>
    public static readonly DiagnosticSpec UnionWithoutCreationMember = Shipped("TYPMOD012", "union の作成の member の無い union 型の禁止", "0.3.0", "CS9385");

    /// <summary>TYPMOD013</summary>
    public static readonly DiagnosticSpec UnionWithoutValue = Shipped("TYPMOD013", "Value の無い union 型の禁止", "0.3.0", "CS9386");

    /// <summary>TYPMOD014</summary>
    public static readonly DiagnosticSpec UnionDeclarationInNonPartialType = Shipped("TYPMOD014", "partial でない型に入れ子の union 宣言の形の禁止", "0.3.0");

    /// <summary>TYPMOD015
    /// 0.3.0 の Result から default が case を持たない全ての union の struct への拡大
    /// default が None の Option は対象外</summary>
    public static readonly DiagnosticSpec UninitializedUnion = Shipped("TYPMOD015", "default と引数なしの構築による、case を持たない union の値の禁止", "0.3.0");

    /// <summary>TYPMOD016
    /// 0.3.0 の Result から Option への拡大
    /// 0.6.0 の Result と Option から全ての union への拡大</summary>
    public static readonly DiagnosticSpec ResultValueCast = Shipped("TYPMOD016", "union の Value の case 型への cast による取り出しの禁止", "0.3.0");

    /// <summary>TYPMOD017
    /// 0.3.0 の式文の呼び出しから new と ?. の式・override した method と実装した interface の method の属性への拡大
    /// 理由の文の表示</summary>
    public static readonly DiagnosticSpec MustUseDiscarded = Analyzer("TYPMOD017", "MustUse の型と method の値を式文で捨てること", DiagnosticLevel.Warning) with
    {
        Lifecycle = new Lifecycle.Shipped("0.3.0"),
    };

    /// <summary>TYPMOD018</summary>
    public static readonly DiagnosticSpec ClosedEnumWithoutZero = Shipped("TYPMOD018", "0 に当たる member の無い閉じた enum の禁止", "0.3.0");

    /// <summary>TYPMOD019</summary>
    public static readonly DiagnosticSpec ClosedEnumConversion = Shipped("TYPMOD019", "名前付きの member に当たらない値の閉じた enum への変換の禁止", "0.3.0");

    /// <summary>TYPMOD020</summary>
    public static readonly DiagnosticSpec ClosedEnumArithmetic = Shipped("TYPMOD020", "名前付きの member に当たらない値を作る閉じた enum の演算の禁止", "0.3.0");

    /// <summary>TYPMOD021</summary>
    public static readonly DiagnosticSpec CatchAllArm = Analyzer("TYPMOD021", "閉じた型の case を挙げず、後から足す case を受け取る arm の禁止", DiagnosticLevel.Disabled) with
    {
        Lifecycle = new Lifecycle.Shipped("0.3.0"),
    };

    /// <summary>TYPMOD022</summary>
    public static readonly DiagnosticSpec WeakenedDiagnostic = Shipped("TYPMOD022", "TypeModeling の診断を設定、#pragma、SuppressMessage で弱めることの禁止", "0.4.0") with
    {
        Configurable = false,
    };

    /// <summary>TYPMOD023</summary>
    public static readonly DiagnosticSpec ValueObjectShape = Shipped("TYPMOD023", "Parse を経ない構築と書込の経路を持つ値オブジェクトの宣言の禁止", "0.5.0");

    /// <summary>TYPMOD024</summary>
    public static readonly DiagnosticSpec ValueObjectConstructedOutside = Shipped("TYPMOD024", "値オブジェクトの宣言の外での new による構築の禁止", "0.5.0");

    /// <summary>TYPMOD101</summary>
    public static readonly DiagnosticSpec ClosedSwitchNotExhaustive = Suppression("TYPMOD101", "閉じた型の全ての値を扱う switch 式への CS8509 の抑止", "CS8509", "0.3.0");

    /// <summary>TYPMOD102</summary>
    public static readonly DiagnosticSpec ClosedEnumUnnamedValue = Suppression("TYPMOD102", "閉じた enum の全ての member を扱う switch 式への CS8524 の抑止", "CS8524", "0.3.0");

    /// <summary>TYPMOD103</summary>
    public static readonly DiagnosticSpec ClosedSwitchGuardedRemainder = Suppression("TYPMOD103", "閉じた型の全ての値を when の無い arm が扱う switch 式への CS8846 の抑止", "CS8846", "0.3.0");

    /// <summary>TYPMOD201</summary>
    public static readonly DiagnosticSpec AnalyzerProjectMissing = Build("TYPMOD201", "checkout に analyzer か code fix の project が無い build の禁止", new Lifecycle.Shipped("0.4.0"));

    /// <summary>TYPMOD202</summary>
    public static readonly DiagnosticSpec AnalyzersDisabled = Build("TYPMOD202", "RunAnalyzers か RunAnalyzersDuringBuild で analyzer を止めた build の禁止", new Lifecycle.Shipped("0.4.0"));

    /// <summary>TYPMOD203</summary>
    public static readonly DiagnosticSpec AnalyzerNotAttached = Build("TYPMOD203", "project の analyzer に TypeModeling の analyzer が無い build の禁止", new Lifecycle.Shipped("0.4.0"));

    /// <summary>TYPMOD204</summary>
    public static readonly DiagnosticSpec AnalysisPropsNotImported = Build("TYPMOD204", "TypeModeling.Analysis.props を取り込まない C# の project を含む solution の build の禁止", new Lifecycle.Shipped("0.4.0"));

    private static DiagnosticSpec Analyzer(string id, string title, DiagnosticLevel level, string? counterpart = null) =>
        new(id, title)
        {
            Mechanism = DiagnosticMechanism.Analyzer,
            DefaultLevel = level,
            LanguageCounterpart = counterpart,
            Lifecycle = new Lifecycle.Unshipped(),
        };

    private static DiagnosticSpec Shipped(string id, string title, string release, string? counterpart = null) =>
        Analyzer(id, title, DiagnosticLevel.Error, counterpart) with { Lifecycle = new Lifecycle.Shipped(release) };

    private static DiagnosticSpec Suppression(string id, string title, string suppressed, string release) =>
        new(id, title)
        {
            Mechanism = DiagnosticMechanism.Suppressor,
            DefaultLevel = DiagnosticLevel.Suppression,
            LanguageCounterpart = suppressed,
            Lifecycle = new Lifecycle.Shipped(release),
        };

    private static DiagnosticSpec Build(string id, string title, Lifecycle lifecycle) =>
        new(id, title)
        {
            Mechanism = DiagnosticMechanism.Build,
            DefaultLevel = DiagnosticLevel.Error,
            Lifecycle = lifecycle,
        };
}
