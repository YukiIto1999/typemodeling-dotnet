namespace TypeModeling.Specification;

/// <summary>TypeModeling の診断の一覧
/// 仕組みごとの診断の作り方</summary>
public static partial class Diagnostics
{
    private static DiagnosticSpec Analyzer(
        string id,
        string title,
        DiagnosticLevel level,
        string? counterpart = null
    ) =>
        new(id, title)
        {
            Mechanism = DiagnosticMechanism.Analyzer,
            DefaultLevel = level,
            LanguageCounterpart = counterpart,
            Lifecycle = new Lifecycle.Unshipped(),
        };

    private static DiagnosticSpec Shipped(
        string id,
        string title,
        string release,
        string? counterpart = null
    ) =>
        Analyzer(id, title, DiagnosticLevel.Error, counterpart) with
        {
            Lifecycle = new Lifecycle.Shipped(release),
        };

    private static DiagnosticSpec Suppression(
        string id,
        string title,
        string suppressed,
        string release
    ) =>
        new(id, title)
        {
            Mechanism = DiagnosticMechanism.Suppressor,
            DefaultLevel = DiagnosticLevel.Suppression,
            LanguageCounterpart = suppressed,
            Lifecycle = new Lifecycle.Shipped(release),
        };

    private static DiagnosticSpec Build(string id, string title, Lifecycle lifecycle) =>
        new(id, title)
        {
            Mechanism = DiagnosticMechanism.Build,
            DefaultLevel = DiagnosticLevel.Error,
            Lifecycle = lifecycle,
        };
}
