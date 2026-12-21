namespace TypeModeling.Domain;

/// <summary>構築できないことで到達不能と不在を型に現す無人の型</summary>
/// <remarks>起こり得ない型引数の位置に置く標識</remarks>
public sealed class Never
{
    /// <summary>インスタンス生成の拒否</summary>
    private Never() => throw new InvalidOperationException("Never は構築できない。");

    /// <summary>任意の型への変換</summary>
    /// <remarks>Never の値は作れないので、呼べる値が無く本体は到達しない。Result&lt;T, Never&gt; の失敗の側などを任意の型に合わせるのに使う</remarks>
    /// <typeparam name="T">変換先の型</typeparam>
    /// <returns>返らない</returns>
    /// <exception cref="InvalidOperationException">構築を経ない Never の値で呼んだとき</exception>
    public T Absurd<T>() => throw new InvalidOperationException("Never の値は存在しない。");
}
