namespace TypeModeling.Specification;

/// <summary>TypeModeling の code fix の一覧
/// 値オブジェクトとデータ型の形の code fix</summary>
public static partial class CodeFixes
{
    /// <summary>[Equatable] の class の record への書き換え</summary>
    public static readonly CodeFixSpec MigrateEquatableClass = Fix(
        "TypeModeling.MigrateEquatableClass",
        "[Equatable] の sealed partial class を、get だけの property を位置引数にした sealed record に書き換え、生成した With の method の呼び出しを with 式に書き換える",
        Diagnostics.EquatableClassMigratable
    );
}
