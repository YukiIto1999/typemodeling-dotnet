namespace TypeModeling.Domain;

/// <summary>値を使わずに捨てる呼び出しを警告させる標識</summary>
/// <remarks>
/// Rust の must_use に当たる標識
/// 型に付けたときの対象はその型の値
/// method に付けたときの対象はその method の呼び出しの値
/// 対象を式文で捨てたときの TYPMOD017 の警告
/// 示した理由は診断の文に含める内容
/// </remarks>
[AttributeUsage(
    AttributeTargets.Class
        | AttributeTargets.Struct
        | AttributeTargets.Interface
        | AttributeTargets.Method,
    Inherited = false,
    AllowMultiple = false
)]
public sealed class MustUseAttribute : Attribute
{
    /// <summary>理由を示さない標識</summary>
    public MustUseAttribute() { }

    /// <summary>値を使う理由を示す標識</summary>
    /// <param name="reason">
    /// 値を捨てると何が起きるか
    /// TYPMOD017 の診断の文に含める内容
    /// </param>
    public MustUseAttribute(string reason) => Reason = reason;

    /// <summary>
    /// 値を使う理由
    /// 示さなければ null
    /// </summary>
    public string? Reason { get; }
}
