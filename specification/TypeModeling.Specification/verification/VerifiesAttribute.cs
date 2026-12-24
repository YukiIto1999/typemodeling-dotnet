namespace TypeModeling.Specification;

/// <summary>テストが確かめる能力
/// 能力の置き場の型と field の名前での名指しと存在しない能力の compile での失敗</summary>
/// <param name="holder">能力の置き場の static class(「{群}Capabilities」)</param>
/// <param name="field">能力の field の名前
/// nameof での記述</param>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Method,
    AllowMultiple = true,
    Inherited = false
)]
public sealed class VerifiesAttribute(Type holder, string field) : Attribute
{
    /// <summary>能力の置き場の static class</summary>
    public Type Holder { get; } = holder;

    /// <summary>能力の field の名前</summary>
    public string Field { get; } = field;
}
