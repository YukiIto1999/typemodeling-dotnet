using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Facts;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>[Equatable] の class とそれを case に持つ閉じた class の record への書き換え</summary>
/// <remarks>
/// get だけの property を位置引数にした case の sealed record と閉じた class の abstract record への一度の書き換え
/// 閉じた class の値どうしの == と != の参照の比較を保つ object.ReferenceEquals への書き換え
/// 理由: record が合成する構造の等価の演算子
/// 生成した With の method が record に無いための solution の呼び出しの with 式への書き換えと cref の property への書き換え
/// 位置引数の名前が property の名前であるためのコンストラクタの名前付きの引数の property の名前への書き換え
/// With の method を呼び出し以外で使う箇所（method group か nameof）があるときの書き換えの省略
/// FixAll は基底の順に書き換える FixAll
/// 理由: 二つの型が互いの With とコンストラクタを使うときの書き換えの重なり
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateEquatableClassFix)), Shared]
public sealed partial class MigrateEquatableClassFix : TypeMigrationFix
{
    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD325"];

    /// <summary>書き換えの一文</summary>
    protected override string Title =>
        "[Equatable] の class とそれを case に持つ閉じた class を、get だけの property を位置引数にした record に書き換え、生成した With の method の呼び出しを with 式に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    protected override string EquivalenceKey => "TypeModeling.MigrateEquatableClass";

    /// <summary>class の宣言と With の method の利用とコンストラクタの名前付きの引数と閉じた class の比較の書き換え</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="type">[Equatable] の class か閉じた class</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>書き換えた solution
    /// record にできない形か With の method を呼び出し以外で使うときの null</returns>
    protected override async Task<Solution?> MigrateAsync(
        Solution solution,
        INamedTypeSymbol type,
        CancellationToken cancellationToken
    )
    {
        if (
            type
                .DeclaringSyntaxReferences.Select(reference =>
                    MigrationSyntax.UserDocument(solution, reference.SyntaxTree)
                )
                .FirstOrDefault(found => found is not null)
            is not { } document
        )
            return null;

        var compilation = (
            await document.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false)
        )!;
        var targets = EquatableRecordShape.Targets(type, compilation, cancellationToken);
        if (targets.IsEmpty)
            return null;

        var plans = new Dictionary<DocumentId, EquatableDocumentPlan>();
        foreach (var target in targets)
        {
            var declared = solution.GetDocument(target.Declaration.SyntaxTree)!;
            Plan(plans, declared)
                .Declarations.Add(
                    target.Declaration.Span,
                    Parts(target, compilation, cancellationToken)
                );
            foreach (var (property, with) in Withs(target))
            {
                if (
                    !await RewriteWithAsync(solution, with, property, plans, cancellationToken)
                        .ConfigureAwait(false)
                )
                    return null;
            }

            if (target.Constructor is { } constructor)
                await RenameArgumentsAsync(
                        solution,
                        compilation
                            .GetSemanticModel(constructor.SyntaxTree)
                            .GetDeclaredSymbol(constructor, cancellationToken)!,
                        target.Properties,
                        plans,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
        }

        if (targets.Length > 1)
            await KeepReferenceComparisonsAsync(
                    solution,
                    document.Project.Id,
                    [.. targets.Select(target => target.Type)],
                    plans,
                    cancellationToken
                )
                .ConfigureAwait(false);
        return await ApplyAsync(solution, plans, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>property と生成した With の method の組</summary>
    /// <param name="target">書き換える宣言</param>
    /// <returns>generator が生成した With の method がある property の名前とその method</returns>
    private static IEnumerable<(string Property, IMethodSymbol Method)> Withs(
        EquatableRecordTarget target
    ) =>
        target
            .Properties.Select(property =>
                (
                    Property: property.Name,
                    Method: target
                        .Type.GetMembers("With" + property.Name)
                        .OfType<IMethodSymbol>()
                        .FirstOrDefault(method => GeneratedSyntax.IsGenerated(method))
                )
            )
            .Where(pair => pair.Method is not null);

    /// <summary>文書ごとの書き換えの計画の solution への適用</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>計画の文書の構文木を書き換えた solution</returns>
    private static async Task<Solution> ApplyAsync(
        Solution solution,
        Dictionary<DocumentId, EquatableDocumentPlan> plans,
        CancellationToken cancellationToken
    )
    {
        foreach (var entry in plans)
        {
            var root = (
                await solution
                    .GetDocument(entry.Key)!
                    .GetSyntaxRootAsync(cancellationToken)
                    .ConfigureAwait(false)
            )!;
            solution = solution.WithDocumentSyntaxRoot(entry.Key, entry.Value.Apply(root));
        }

        return solution;
    }

    /// <summary>文書の書き換えの計画の取得</summary>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="document">文書</param>
    /// <returns>文書の計画
    /// 無いときに足した空の計画</returns>
    private static EquatableDocumentPlan Plan(
        Dictionary<DocumentId, EquatableDocumentPlan> plans,
        Document document
    )
    {
        if (!plans.TryGetValue(document.Id, out var plan))
        {
            plan = new EquatableDocumentPlan();
            plans.Add(document.Id, plan);
        }

        return plan;
    }
}
