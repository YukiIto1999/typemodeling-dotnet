namespace TypeModeling.Domain;

/// <summary>case の宣言の順と member の宣言の順の辞書式による順序の生成を求める標識</summary>
/// <remarks>値オブジェクトでは基底値の順序を使う。順序は等価と一致し、比較の演算子は CompareTo と一致する</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class ComparableAttribute : Attribute;
