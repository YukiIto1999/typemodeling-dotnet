namespace TypeModeling.Domain;

/// <summary>case の宣言の順と member の宣言の順の辞書式による順序の生成を求める標識</summary>
/// <remarks>
/// 値オブジェクトでの基底値の順序の使用
/// 等価と一致する順序
/// CompareTo と一致する比較の演算子
/// </remarks>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    Inherited = false,
    AllowMultiple = false
)]
public sealed class ComparableAttribute : Attribute;
