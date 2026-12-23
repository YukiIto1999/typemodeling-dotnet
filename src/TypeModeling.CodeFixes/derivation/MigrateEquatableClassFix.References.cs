using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>With の method の利用とコンストラクタの名前付きの引数の書き換えの登録</summary>
public sealed partial class MigrateEquatableClassFix
{
    /// <summary>With の method の利用の書き換えの登録</summary>
    /// <param name="solution">solution</param>
    /// <param name="with">生成した With の method</param>
    /// <param name="property">With の method が変える property の名前</param>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>全ての利用が一つの引数の呼び出しか cref なら true</returns>
    private static async Task<bool> RewriteWithAsync(
        Solution solution,
        IMethodSymbol with,
        string property,
        Dictionary<DocumentId, EquatableDocumentPlan> plans,
        CancellationToken cancellationToken
    )
    {
        var references = await SymbolFinder
            .FindReferencesAsync(with, solution, cancellationToken)
            .ConfigureAwait(false);
        foreach (
            var location in references
                .SelectMany(reference => reference.Locations)
                .Select(found => found.Location)
        )
        {
            if (MigrationSyntax.UserDocument(solution, location.SourceTree) is not { } document)
                continue;

            var root = (
                await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false)
            )!;
            var name = root.FindToken(location.SourceSpan.Start, findInsideTrivia: true).Parent;
            var invocation = name?.Parent switch
            {
                MemberAccessExpressionSyntax access
                    when access.Name == name
                        && access.IsKind(SyntaxKind.SimpleMemberAccessExpression) => access.Parent
                    as InvocationExpressionSyntax,
                InvocationExpressionSyntax called when called.Expression == name => called,
                _ => null,
            };
            if (name?.Parent is NameMemberCrefSyntax)
                Plan(plans, document).Crefs[location.SourceSpan.Start] = property;
            else if (
                invocation is { ArgumentList.Arguments.Count: 1 }
                && invocation.ArgumentList.Arguments[0].RefKindKeyword.IsKind(SyntaxKind.None)
            )
                Plan(plans, document).Withs[invocation.Span] = property;
            else
                return false;
        }

        return true;
    }

    /// <summary>コンストラクタの名前付きの引数の名前を位置引数の名前にする書き換えの登録</summary>
    /// <param name="solution">solution</param>
    /// <param name="constructor">消すコンストラクタ</param>
    /// <param name="properties">引数を順に代入する property</param>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>登録の完了</returns>
    private static async Task RenameArgumentsAsync(
        Solution solution,
        IMethodSymbol constructor,
        ImmutableArray<IPropertySymbol> properties,
        Dictionary<DocumentId, EquatableDocumentPlan> plans,
        CancellationToken cancellationToken
    )
    {
        var names = constructor
            .Parameters.Select(
                (parameter, index) => (parameter.Name, Property: properties[index].Name)
            )
            .Where(pair => pair.Name != pair.Property)
            .ToDictionary(pair => pair.Name, pair => pair.Property);
        if (names.Count == 0)
            return;

        var references = await SymbolFinder
            .FindReferencesAsync(constructor, solution, cancellationToken)
            .ConfigureAwait(false);
        foreach (
            var location in references
                .SelectMany(reference => reference.Locations)
                .Select(found => found.Location)
        )
        {
            if (MigrationSyntax.UserDocument(solution, location.SourceTree) is not { } document)
                continue;

            var root = (
                await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false)
            )!;
            var creation = root.FindToken(location.SourceSpan.Start)
                .Parent?.AncestorsAndSelf()
                .OfType<BaseObjectCreationExpressionSyntax>()
                .FirstOrDefault();
            foreach (var argument in creation?.ArgumentList?.Arguments ?? default)
            {
                if (
                    argument.NameColon is { } colon
                    && names.TryGetValue(colon.Name.Identifier.ValueText, out var renamed)
                )
                    Plan(plans, document).Arguments[colon.Name.Identifier.SpanStart] = renamed;
            }
        }
    }
}
