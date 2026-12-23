namespace TypeModeling.Domain;

/// <summary>Parse の検証を経た基底値だけを包む値オブジェクトの構築定型の生成を求める標識</summary>
/// <remarks>基底値の型は Parse の引数の型で、sealed partial class と readonly partial struct に付ける</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class ValueObjectAttribute : Attribute;

/// <summary>撤去した record の形の値オブジェクトの標識</summary>
/// <remarks>生成はせず、TYPMOD305 (Error) とその code fix が [ValueObject] の sealed partial class への書き換えを示すためだけに残す</remarks>
/// <typeparam name="TUnderlying">record の形が包んでいた基底値の型</typeparam>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class ValueObjectAttribute<TUnderlying> : Attribute
{
    /// <summary>値オブジェクトが包む基底値の型</summary>
    public Type Underlying { get; } = typeof(TUnderlying);
}
