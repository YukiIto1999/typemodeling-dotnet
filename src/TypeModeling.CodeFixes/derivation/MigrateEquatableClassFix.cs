using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Facts;
using TypeModeling.CodeFixes.Migration;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;
using DerivationFacts = TypeModeling.Analyzers.Facts.Derivation;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>[Equatable] の class の get だけの property を位置引数にした sealed record への書き換え</summary>
/// <remarks>
/// 生成した With の method が record に無いための solution の呼び出しの with 式への書き換えと cref の property への書き換え
/// 位置引数の名前が property の名前であるためのコンストラクタの名前付きの引数の property の名前への書き換え
/// With の method を呼び出し以外で使う箇所（method group か nameof）があるときの書き換えの省略
/// FixAll は基底の順に書き換える FixAll
/// 理由: 二つの型が互いの With とコンストラクタを使うときの書き換えの重なり
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateEquatableClassFix)), Shared]
public sealed class MigrateEquatableClassFix : TypeMigrationFix
{
    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD325"];

    /// <summary>書き換えの一文</summary>
    protected override string Title => "[Equatable] の sealed partial class を、get だけの property を位置引数にした sealed record に書き換え、生成した With の method の呼び出しを with 式に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    protected override string EquivalenceKey => "TypeModeling.MigrateEquatableClass";

    /// <summary>class の宣言と With の method の利用とコンストラクタの名前付きの引数の書き換え</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="type">[Equatable] の class</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>書き換えた solution
    /// record にできない形か With の method を呼び出し以外で使うときの null</returns>
    protected override async Task<Solution?> MigrateAsync(Solution solution, INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        if (type.DeclaringSyntaxReferences.Select(reference => MigrationSyntax.UserDocument(solution, reference.SyntaxTree)).FirstOrDefault(found => found is not null) is not { } document)
            return null;

        var compilation = (await document.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false))!;
        if (EquatableRecordShape.Candidate(type, compilation, cancellationToken) is not { } candidate)
            return null;

        var plans = new Dictionary<DocumentId, EquatableDocumentPlan>();
        Plan(plans, document).Declaration = (candidate.Declaration.Span, Parts(candidate, type, compilation, cancellationToken));
        var withs = candidate.Properties
            .Select(property => (Property: property.Name, Method: type.GetMembers("With" + property.Name).OfType<IMethodSymbol>()
                .FirstOrDefault(method => method.DeclaringSyntaxReferences.All(reference => EquatableRecordShape.IsGenerated(reference.SyntaxTree)))))
            .Where(pair => pair.Method is not null);
        foreach (var (property, with) in withs)
        {
            if (!await RewriteWithAsync(solution, with, property, plans, cancellationToken).ConfigureAwait(false))
                return null;
        }

        var constructor = compilation.GetSemanticModel(candidate.Constructor.SyntaxTree).GetDeclaredSymbol(candidate.Constructor, cancellationToken)!;
        await RenameArgumentsAsync(solution, constructor, candidate.Properties, plans, cancellationToken).ConfigureAwait(false);
        foreach (var entry in plans)
        {
            var root = (await solution.GetDocument(entry.Key)!.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            solution = solution.WithDocumentSyntaxRoot(entry.Key, entry.Value.Apply(root));
        }

        return solution;
    }

    /// <summary>書き換える前の構文木から決める record の宣言の部分</summary>
    /// <param name="candidate">書き換えられる宣言</param>
    /// <param name="type">[Equatable] の class</param>
    /// <param name="compilation">型の compilation</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>消す member・外す属性・位置引数・位置引数の説明</returns>
    private static EquatableRecordParts Parts(EquatableRecordCandidate candidate, INamedTypeSymbol type, Compilation compilation, CancellationToken cancellationToken)
    {
        var declaration = candidate.Declaration;
        var model = compilation.GetSemanticModel(declaration.SyntaxTree);
        var equatable = compilation.GetTypeByMetadataName(ValueObjectContract.EquatableAttributeMetadataName);
        var properties = candidate.Properties.Select(property => (PropertyDeclarationSyntax)property.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken)).ToArray();
        var removed = properties.Select(property => declaration.Members.IndexOf(property)).Append(declaration.Members.IndexOf(candidate.Constructor)).ToImmutableArray();
        var attributes = declaration.AttributeLists
            .SelectMany((list, index) => list.Attributes.Select((attribute, position) => (List: index, Attribute: position, Syntax: attribute)))
            .Where(found => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(found.Syntax, cancellationToken).Symbol?.ContainingType?.OriginalDefinition, equatable))
            .Select(found => (found.List, found.Attribute))
            .ToImmutableArray();
        var parameters = candidate.Constructor.ParameterList;
        var positional = parameters.WithParameters(SeparatedList(
            parameters.Parameters.Select((parameter, index) => Positional(parameter, properties[index])),
            parameters.Parameters.GetSeparators())).WithoutTrivia();
        var documentation = properties
            .Select((property, index) => (Name: property.Identifier.ValueText, Text: DocumentationText.Element(property, "summary", null) ?? DocumentationText.Element(candidate.Constructor, "param", parameters.Parameters[index].Identifier.ValueText)))
            .Where(entry => entry.Text is not null)
            .Select(entry => (entry.Name, entry.Text!))
            .ToImmutableArray();
        return new EquatableRecordParts(removed, attributes, DerivationFacts.Has(type, ValueObjectContract.ComparableAttributeMetadataName), positional, documentation);
    }

    /// <summary>コンストラクタの引数と property から作る位置引数</summary>
    /// <param name="parameter">コンストラクタの引数</param>
    /// <param name="property">引数を代入する property</param>
    /// <returns>引数の属性・型・既定値と property の名前と property を対象にした property の属性を持つ位置引数</returns>
    private static ParameterSyntax Positional(ParameterSyntax parameter, PropertyDeclarationSyntax property)
    {
        var targeted = property.AttributeLists.Select(list => (list.Target is null
            ? list.WithTarget(AttributeTargetSpecifier(Identifier("property"), Token(TriviaList(), SyntaxKind.ColonToken, TriviaList(Space))))
            : list).WithoutTrivia().WithTrailingTrivia(Space));
        return parameter
            .WithAttributeLists(parameter.AttributeLists.AddRange(targeted))
            .WithIdentifier(Identifier(parameter.Identifier.LeadingTrivia, property.Identifier.Text, parameter.Identifier.TrailingTrivia));
    }

    /// <summary>With の method の利用の書き換えの登録</summary>
    /// <param name="solution">solution</param>
    /// <param name="with">生成した With の method</param>
    /// <param name="property">With の method が変える property の名前</param>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>全ての利用が一つの引数の呼び出しか cref なら true</returns>
    private static async Task<bool> RewriteWithAsync(Solution solution, IMethodSymbol with, string property, Dictionary<DocumentId, EquatableDocumentPlan> plans, CancellationToken cancellationToken)
    {
        var references = await SymbolFinder.FindReferencesAsync(with, solution, cancellationToken).ConfigureAwait(false);
        foreach (var location in references.SelectMany(reference => reference.Locations).Select(found => found.Location))
        {
            if (MigrationSyntax.UserDocument(solution, location.SourceTree) is not { } document)
                continue;

            var root = (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            var name = root.FindToken(location.SourceSpan.Start, findInsideTrivia: true).Parent;
            var invocation = name?.Parent switch
            {
                MemberAccessExpressionSyntax access when access.Name == name && access.IsKind(SyntaxKind.SimpleMemberAccessExpression) => access.Parent as InvocationExpressionSyntax,
                InvocationExpressionSyntax called when called.Expression == name => called,
                _ => null,
            };
            if (name?.Parent is NameMemberCrefSyntax)
                Plan(plans, document).Crefs[location.SourceSpan.Start] = property;
            else if (invocation is { ArgumentList.Arguments.Count: 1 } && invocation.ArgumentList.Arguments[0].RefKindKeyword.IsKind(SyntaxKind.None))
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
        Solution solution, IMethodSymbol constructor, ImmutableArray<IPropertySymbol> properties, Dictionary<DocumentId, EquatableDocumentPlan> plans, CancellationToken cancellationToken)
    {
        var names = constructor.Parameters.Select((parameter, index) => (parameter.Name, Property: properties[index].Name))
            .Where(pair => pair.Name != pair.Property).ToDictionary(pair => pair.Name, pair => pair.Property);
        if (names.Count == 0)
            return;

        var references = await SymbolFinder.FindReferencesAsync(constructor, solution, cancellationToken).ConfigureAwait(false);
        foreach (var location in references.SelectMany(reference => reference.Locations).Select(found => found.Location))
        {
            if (MigrationSyntax.UserDocument(solution, location.SourceTree) is not { } document)
                continue;

            var root = (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            var creation = root.FindToken(location.SourceSpan.Start).Parent?.AncestorsAndSelf().OfType<BaseObjectCreationExpressionSyntax>().FirstOrDefault();
            foreach (var argument in creation?.ArgumentList?.Arguments ?? default)
            {
                if (argument.NameColon is { } colon && names.TryGetValue(colon.Name.Identifier.ValueText, out var renamed))
                    Plan(plans, document).Arguments[colon.Name.Identifier.SpanStart] = renamed;
            }
        }
    }

    /// <summary>文書の書き換えの計画の取得</summary>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="document">文書</param>
    /// <returns>文書の計画
    /// 無いときに足した空の計画</returns>
    private static EquatableDocumentPlan Plan(Dictionary<DocumentId, EquatableDocumentPlan> plans, Document document)
    {
        if (!plans.TryGetValue(document.Id, out var plan))
        {
            plan = new EquatableDocumentPlan();
            plans.Add(document.Id, plan);
        }

        return plan;
    }
}
