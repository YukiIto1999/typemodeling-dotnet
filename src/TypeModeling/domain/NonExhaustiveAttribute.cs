namespace TypeModeling.Domain;

/// <summary>定義した assembly の外では後から case と member を足せるものとして扱わせる標識</summary>
/// <remarks>
/// Rust の non_exhaustive に当たる標識
/// 閉じた class・閉じた enum・union 型での外の照合に TYPMOD034 が求める残りの arm
/// 抽象でない class と struct での外での構築・with・positional の分解の TYPMOD035 による禁止
/// 定義した assembly の中では効かない標識
/// </remarks>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum,
    Inherited = false,
    AllowMultiple = false
)]
public sealed class NonExhaustiveAttribute : Attribute;
