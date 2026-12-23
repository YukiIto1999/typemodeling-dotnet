using TypeModeling.Domain;

namespace TypeModeling.Tests.Support;

/// <summary>Parse が成功するはずの入力から値オブジェクトを取り出す補助</summary>
internal static class Parsed
{
    /// <summary>成功の値の取り出し</summary>
    /// <typeparam name="T">値オブジェクトの型</typeparam>
    /// <param name="result">Parse の結果</param>
    /// <returns>成功の値</returns>
    /// <exception cref="InvalidOperationException">Parse の失敗</exception>
    internal static T Value<T>(Result<T, string> result) =>
        result.IsFailed(out var failed, out var value)
            ? throw new InvalidOperationException("Parse が失敗した: " + failed.Failure)
            : value;
}
