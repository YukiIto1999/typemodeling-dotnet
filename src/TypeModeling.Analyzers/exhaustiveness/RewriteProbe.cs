using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>書き換えた構文を元の位置に置いた compiler の判定</summary>
/// <remarks>pattern の網羅と到達と変数の scope の判定そのものは compiler の担当</remarks>
internal sealed class RewriteProbe
{
    /// <summary>試験の構文を探す annotation の種類</summary>
    private const string ProbeAnnotationKind = "TypeModeling.RewriteProbe";

    /// <summary>当たる値の残らない arm と case のラベルのエラーの ID</summary>
    private static readonly string[] SubsumedIds = ["CS8510", "CS8120"];

    /// <summary>試験の tree の書き換えた構文</summary>
    private readonly SyntaxNode placed;

    /// <summary>書き換えた構文の範囲のエラー</summary>
    private readonly ImmutableArray<Diagnostic> errors;

    /// <summary>書き換えた構文の試験の tree への配置と判定</summary>
    /// <param name="compilation">試験の tree に差し替える元の compilation</param>
    /// <param name="node">元の tree の構文</param>
    /// <param name="rewritten">元の構文の位置に置く構文</param>
    /// <param name="cancellationToken">解析の cancellation token</param>
    internal RewriteProbe(
        ProbeCompilation compilation,
        SyntaxNode node,
        SyntaxNode rewritten,
        CancellationToken cancellationToken
    )
    {
        var annotation = new SyntaxAnnotation(ProbeAnnotationKind);
        var model = compilation.Replace(
            node.SyntaxTree,
            node.SyntaxTree.GetRoot(cancellationToken)
                .ReplaceNode(node, rewritten.WithAdditionalAnnotations(annotation))
        );
        placed = model.SyntaxTree.GetRoot(cancellationToken).GetAnnotatedNodes(annotation).Single();
        errors =
        [
            .. model
                .GetDiagnostics(placed.Span, cancellationToken)
                .Where(diagnostic => diagnostic.DefaultSeverity == DiagnosticSeverity.Error),
        ];
    }

    /// <summary>書き換えた構文のどこかにエラーがあるかの判定</summary>
    internal bool HasErrors => !errors.IsEmpty;

    /// <summary>印の付いた構文のどれかにエラーがあるかの判定</summary>
    /// <param name="part">書き換えた構文の一部に付けた印</param>
    /// <returns>印の付いた構文の範囲にエラーがあれば true</returns>
    internal bool HasErrorsIn(SyntaxAnnotation part) =>
        placed
            .GetAnnotatedNodes(part)
            .Any(node => errors.Any(error => error.Location.SourceSpan.OverlapsWith(node.Span)));

    /// <summary>印の付いた全ての pattern とラベルに当たる値が残らないかの判定</summary>
    /// <param name="part">書き換えた構文の一部に付けた印</param>
    /// <returns>印の付いた構文の全ての範囲に当たる値の残らないエラーがあれば true</returns>
    internal bool Subsumed(SyntaxAnnotation part) =>
        placed
            .GetAnnotatedNodes(part)
            .All(node =>
                errors.Any(error =>
                    SubsumedIds.Contains(error.Id)
                    && error.Location.SourceSpan.OverlapsWith(node.Span)
                )
            );
}
