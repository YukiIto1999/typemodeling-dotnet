namespace TypeModeling.Testing.Tests.Closure;

/// <summary>process の環境変数の一時的な上書きと破棄による上書きの前の値の復元</summary>
/// <remarks>
/// この project で環境変数を読む唯一の型
/// 読むのは復元のための上書きの前の値だけ
/// 理由: 検証の対象が呼び出し元の process の環境変数を読む振る舞い
/// 上書きの process 全体への波及
/// 使うテストの並行の禁止
/// </remarks>
internal sealed class EnvironmentVariableOverride : IDisposable
{
    /// <summary>上書きした変数の名前</summary>
    private readonly string _name;

    /// <summary>上書きの前の値
    /// null は変数が無かったこと</summary>
    private readonly string? _original;

    /// <summary>環境変数の上書き</summary>
    /// <param name="name">上書きする変数の名前</param>
    /// <param name="value">上書きする値
    /// null は変数の削除</param>
    internal EnvironmentVariableOverride(string name, string? value)
    {
        _name = name;
        _original = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }

    /// <summary>上書きの前の値の復元</summary>
    public void Dispose() => Environment.SetEnvironmentVariable(_name, _original);
}
