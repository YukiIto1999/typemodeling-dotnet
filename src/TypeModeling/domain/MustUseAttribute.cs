namespace TypeModeling.Domain;

/// <summary>値を使わずに捨てる呼び出しを警告させる標識</summary>
/// <remarks>
/// Rust の must_use に当たる。型に付けるとその型の値を、method に付けるとその method の呼び出しの値を、式文で捨てると TYPMOD017 が警告し、
/// 理由を示せば診断の文に含める
/// </remarks>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Method,
    Inherited = false,
    AllowMultiple = false)]
public sealed class MustUseAttribute : Attribute
{
    /// <summary>理由を示さない標識</summary>
    public MustUseAttribute()
    {
    }

    /// <summary>値を使う理由を示す標識</summary>
    /// <param name="reason">値を捨てると何が起きるか。TYPMOD017 の診断の文に含める</param>
    public MustUseAttribute(string reason) => Reason = reason;

    /// <summary>値を使う理由。示さなければ null</summary>
    public string? Reason { get; }
}
