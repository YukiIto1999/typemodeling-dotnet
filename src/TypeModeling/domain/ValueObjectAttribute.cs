namespace TypeModeling.Domain;

/// <summary>Parse の検証を経た基底値だけを包む値オブジェクトの構築定型の生成を求める標識</summary>
/// <remarks>
/// 基底値の型は Parse の引数の型
/// 付ける先は sealed partial class と readonly partial struct
/// </remarks>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    Inherited = false,
    AllowMultiple = false
)]
public sealed class ValueObjectAttribute : Attribute;

/// <summary>撤去した record の形の値オブジェクトの標識</summary>
/// <remarks>
/// 生成しない標識
/// 残す理由: TYPMOD305 (Error) とその code fix による [ValueObject] の sealed partial class への書き換えの提示
/// </remarks>
/// <typeparam name="TUnderlying">record の形が包んでいた基底値の型</typeparam>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class ValueObjectAttribute<TUnderlying> : Attribute
{
    /// <summary>値オブジェクトが包む基底値の型</summary>
    public Type Underlying { get; } = typeof(TUnderlying);
}
