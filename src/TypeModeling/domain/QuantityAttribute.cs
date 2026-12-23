namespace TypeModeling.Domain;

/// <summary>数の基底値を持つ値オブジェクトを一つの単位の量にして同じ単位の演算の生成を求める標識</summary>
/// <remarks>
/// 単位ごとに一つの型の宣言
/// 単位の合わない演算は型が合わずに compile の時の拒否
/// 単位を外すのは Value の明示の読み出し
/// </remarks>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    Inherited = false,
    AllowMultiple = false
)]
public sealed class QuantityAttribute : Attribute;
