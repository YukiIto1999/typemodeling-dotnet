using System.Diagnostics.CodeAnalysis;

namespace TypeModeling.Domain;

/// <summary>構築できないことで到達不能と不在を型に現す無人の型</summary>
/// <remarks>起こり得ない型引数の位置に置く標識</remarks>
[SuppressMessage("Major Code Smell", "S3453:Classes should not have only \"private\" constructors", Justification = "構築できないことがこの bottom 型の目的である。")]
public sealed class Never
{
    /// <summary>インスタンス生成の拒否</summary>
    [SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed", Justification = "公開の既定の constructor を生まず、reflection からの構築も拒むために置く constructor で、呼ばれないことが目的である。")]
    private Never() => throw new InvalidOperationException("Never は構築できない。");

    /// <summary>任意の型への変換</summary>
    /// <remarks>Never の値は作れないので、呼べる値が無く本体は到達しない。Result&lt;T, Never&gt; の失敗の側などを任意の型に合わせるのに使う</remarks>
    /// <typeparam name="T">変換先の型</typeparam>
    /// <returns>返らない</returns>
    /// <exception cref="InvalidOperationException">構築を経ない Never の値で呼んだとき</exception>
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Never の値を受け取ることが要点で、static にすると Never の値なしで呼べてしまう。")]
    [SuppressMessage("Minor Code Smell", "S2325:Methods and properties that don't access instance data should be static", Justification = "Never の値を受け取ることが要点で、static にすると Never の値なしで呼べてしまう。")]
    public T Absurd<T>() => throw new InvalidOperationException("Never の値は存在しない。");
}
