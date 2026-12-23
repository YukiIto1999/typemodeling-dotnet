namespace TypeModeling.Domain;

/// <summary>定義した assembly の外では後から case と member を足せるものとして扱わせる標識</summary>
/// <remarks>
/// Rust の non_exhaustive に当たる。閉じた class、閉じた enum、union 型では、外の照合に残りの arm を TYPMOD034 が要る。
/// 抽象でない class と struct では、外での構築、with、positional の分解を TYPMOD035 が禁じる。定義した assembly の中では効かない
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum, Inherited = false, AllowMultiple = false)]
public sealed class NonExhaustiveAttribute : Attribute;
