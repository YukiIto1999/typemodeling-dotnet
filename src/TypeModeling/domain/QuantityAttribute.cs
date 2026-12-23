namespace TypeModeling.Domain;

/// <summary>数の基底値を持つ値オブジェクトを一つの単位の量にし、同じ単位の演算の生成を求める標識</summary>
/// <remarks>単位ごとに一つの型を宣言する。単位の合わない演算は型が合わずに compile の時に拒まれ、単位を外すのは Value の明示の読み出し</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class QuantityAttribute : Attribute;
