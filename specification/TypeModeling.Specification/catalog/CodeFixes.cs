namespace TypeModeling.Specification;

/// <summary>TypeModeling の code fix の一覧</summary>
/// <remarks>ID: code fix の equivalence key で「TypeModeling.」と書き換えの名前からなる文字列</remarks>
public static partial class CodeFixes
{
    /// <summary>union の値への型の pattern の Value への pattern への書き換え</summary>
    public static readonly CodeFixSpec AddUnionValueAccess = Fix(
        "TypeModeling.AddUnionValueAccess",
        "照合の対象に .Value を足し、型の pattern を case の値へ当てる",
        Diagnostics.UnionTypePatternBeforeCSharp15
    );

    /// <summary>Value の property pattern の Value の式への照合への書き換え</summary>
    public static readonly CodeFixSpec UseUnionValueExpression = Fix(
        "TypeModeling.UseUnionValueExpression",
        "{ Value: p } の pattern を .Value への照合に書き換える",
        Diagnostics.UnionValuePatternBeforeCSharp15
    );

    /// <summary>網羅の意図の switch 文への扱わない値の節の追加</summary>
    public static readonly CodeFixSpec AddMissingCases = new(
        "TypeModeling.AddMissingCases",
        "扱わない case の節を足す"
    )
    {
        Fixes =
        [
            Diagnostics.ExhaustiveStatementMissesCase,
            Diagnostics.ClosedSwitchStatementNotExhaustive,
        ],
    };

    /// <summary>参照で比べる member が列だけの型への列を要素で比べる等価の記述</summary>
    public static readonly CodeFixSpec AddSequenceEquality = new(
        "TypeModeling.AddSequenceEquality",
        "列の member を要素で比べる Equals と GetHashCode を書く"
    )
    {
        Fixes = [Diagnostics.CaseEqualityByReference, Diagnostics.EquatableMemberByReference],
    };

    /// <summary>null の arm の追加</summary>
    public static readonly CodeFixSpec AddNullArm = Fix(
        "TypeModeling.AddNullArm",
        "null の arm を足す",
        Diagnostics.UnionNullUnhandled
    );

    /// <summary>[Union] の宣言の union 宣言への書き換え</summary>
    public static readonly CodeFixSpec MigrateUnionDeclaration = Fix(
        "TypeModeling.MigrateUnionDeclaration",
        "[Union] の Case の宣言を C# 15 の union 宣言に書き換える",
        Diagnostics.UnionDeclarationMigratable,
        Diagnostics.BoxingUnionDeclarationMigratable
    );

    /// <summary>Value への照合の union の照合への書き換え</summary>
    public static readonly CodeFixSpec MigrateUnionMatching = Fix(
        "TypeModeling.MigrateUnionMatching",
        ".Value を外し、case の値を unwrap しない pattern を { Value: p } に包む",
        Diagnostics.UnionMatchingMigratable
    );

    /// <summary>入れ子の union への照合の一つの pattern への書き換え</summary>
    public static readonly CodeFixSpec MigrateNestedUnionMatching = Fix(
        "TypeModeling.MigrateNestedUnionMatching",
        "入れ子の .Value の switch を一つの入れ子の pattern に書き換える",
        Diagnostics.NestedUnionMatchingMigratable
    );

    /// <summary>interface の case からの new の union 変換への書き換え</summary>
    public static readonly CodeFixSpec MigrateUnionInterfaceConversion = Fix(
        "TypeModeling.MigrateUnionInterfaceConversion",
        "interface の case の値からの new を暗黙の union 変換に書き換える",
        Diagnostics.UnionInterfaceConversionMigratable
    );

    /// <summary>[Closed] abstract の closed への書き換え</summary>
    public static readonly CodeFixSpec MigrateClosedClass = Fix(
        "TypeModeling.MigrateClosedClass",
        "[Closed] と abstract を外し、C# 15 の closed を付ける",
        Diagnostics.ClosedClassMigratable
    );

    /// <summary>partial コンストラクタの union の Case の形への書き換え
    /// method に付けられない属性を持つ型の利用者が member を書く union の型への書き換え</summary>
    public static readonly CodeFixSpec MigrateUnionPartialConstructorForm = Fix(
        "TypeModeling.MigrateUnionPartialConstructorForm",
        "partial コンストラクタの case を partial void Case の宣言に書き換える(method に付けられない属性を持つ型は、コンストラクタを保つ union の型にする)",
        Diagnostics.UnionPartialConstructorFormRetired
    );

    /// <summary>record の値オブジェクトの class の形への書き換え</summary>
    public static readonly CodeFixSpec MigrateValueObjectRecordForm = Fix(
        "TypeModeling.MigrateValueObjectRecordForm",
        "[ValueObject<T>] の record を [ValueObject] の sealed partial class に書き換える",
        Diagnostics.ValueObjectRecordFormRetired
    );

    private static CodeFixSpec Fix(
        string id,
        string title,
        params ReadOnlySpan<DiagnosticSpec> fixes
    ) => new(id, title) { Fixes = [.. fixes] };
}
