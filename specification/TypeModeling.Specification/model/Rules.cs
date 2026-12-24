using TypeModeling.Domain;

namespace TypeModeling.Specification;

/// <summary>TypeModeling が出す診断</summary>
/// <param name="Id">診断の ID</param>
/// <param name="Title">診断が禁じるものの一文</param>
public sealed record DiagnosticSpec(string Id, string Title)
{
    /// <summary>診断を出す仕組み</summary>
    public required DiagnosticMechanism Mechanism { get; init; }

    /// <summary>既定の重大度</summary>
    public required DiagnosticLevel DefaultLevel { get; init; }

    /// <summary>設定で重大度を変えられるか</summary>
    public bool Configurable { get; init; } = true;

    /// <summary>対応する言語の診断の ID(抑止する診断の場合は抑止の対象)</summary>
    public string? LanguageCounterpart { get; init; }

    /// <summary>出荷の状態</summary>
    public required Lifecycle Lifecycle { get; init; }
}

/// <summary>診断を出す仕組み</summary>
[Closed]
public enum DiagnosticMechanism
{
    /// <summary>analyzer と generator</summary>
    Analyzer,

    /// <summary>コンパイラの診断を外す suppressor</summary>
    Suppressor,

    /// <summary>MSBuild の target</summary>
    Build,
}

/// <summary>診断の既定の重大度</summary>
[Closed]
public enum DiagnosticLevel
{
    /// <summary>error</summary>
    Error,

    /// <summary>warning</summary>
    Warning,

    /// <summary>info
    /// build を止めずに IDE で移行などを提案する重大度</summary>
    Info,

    /// <summary>既定で無効
    /// 設定での有効化</summary>
    Disabled,

    /// <summary>suppressor の抑止
    /// 重大度を持たない扱い</summary>
    Suppression,
}

/// <summary>診断の出荷の状態</summary>
[Closed]
public abstract record Lifecycle
{
    private Lifecycle() { }

    /// <summary>出荷済み</summary>
    /// <param name="Release">最初に出荷した版</param>
    public sealed record Shipped(string Release) : Lifecycle;

    /// <summary>次の版での出荷</summary>
    public sealed record Unshipped : Lifecycle;

    /// <summary>廃止済み</summary>
    /// <param name="Release">廃止した版</param>
    public sealed record Removed(string Release) : Lifecycle;
}

/// <summary>TypeModeling の code fix</summary>
/// <param name="Id">code fix の equivalence key</param>
/// <param name="Title">書き換えの一文</param>
public sealed record CodeFixSpec(string Id, string Title)
{
    /// <summary>code fix を提示する診断</summary>
    public required IReadOnlyList<DiagnosticSpec> Fixes { get; init; }
}
