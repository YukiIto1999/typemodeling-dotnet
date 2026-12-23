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
using TypeModeling.Analyzers.Facts;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.ValueObject;

/// <summary>[ValueObject&lt;T&gt;] の record を [ValueObject] の sealed partial class への書き換え</summary>
/// <remarks>
/// 旧い形の Parse は基底値を返す形で 0.6.0 より前の generator の Create による自身の型への包み
/// 新しい形の Parse は自身の型を返す形
/// 旧い Parse の本体を保つ Validate への改名
/// Validate の結果を包む Parse の追加
/// solution の Create の呼び出しの Parse への書き換え
/// 書き込める member の無い <c>x with { }</c> の <c>x</c> への書き換え
/// 0.6.0 の generator が旧い形から Create を生成しないための型の Create として解決できない名前での Create の呼び出しの探索
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateValueObjectRecordFormFix)), Shared]
public sealed class MigrateValueObjectRecordFormFix : TypeMigrationFix
{
    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD305"];

    /// <summary>書き換えの一文</summary>
    protected override string Title => "[ValueObject<T>] の record を [ValueObject] の sealed partial class に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    protected override string EquivalenceKey => "TypeModeling.MigrateValueObjectRecordForm";

    /// <summary>利用者の文書にある record の宣言</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="type">[ValueObject&lt;T&gt;] の record</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>宣言と文書の組
    /// 位置引数を持つ宣言があるときの null</returns>
    private static async Task<List<(RecordDeclarationSyntax Syntax, Document Document)>?> RecordDeclarationsAsync(Solution solution, INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var declarations = new List<(RecordDeclarationSyntax Syntax, Document Document)>();
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (MigrationSyntax.UserDocument(solution, reference.SyntaxTree) is not { } owner)
                continue;

            if (await reference.GetSyntaxAsync(cancellationToken).ConfigureAwait(false) is not RecordDeclarationSyntax { ParameterList: null } record)
                return null;

            declarations.Add((record, owner));
        }

        return declarations;
    }

    /// <summary>record の宣言と旧い Parse と Create の呼び出しと with 式の書き換え</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="type">[ValueObject&lt;T&gt;] の record</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>書き換えた solution
    /// Parse が旧い形の署名でないか位置引数を持つときの null</returns>
    protected override async Task<Solution?> MigrateAsync(Solution solution, INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        if (await RecordDeclarationsAsync(solution, type, cancellationToken).ConfigureAwait(false) is not { Count: > 0 } declarations)
            return null;

        var compilation = (await declarations[0].Document.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false))!;
        var recordForm = compilation.GetTypeByMetadataName(ValueObjectContract.RecordFormAttributeMetadataName);
        var result = compilation.GetTypeByMetadataName(ValueObjectContract.ResultMetadataName);
        if (recordForm is null || result is null || ValueObjectContract.Marker(type, recordForm) is not { } marker ||
            OldParse(type, marker.Underlying, result) is not { } parse ||
            await parse.DeclaringSyntaxReferences[0].GetSyntaxAsync(cancellationToken).ConfigureAwait(false) is not MethodDeclarationSyntax parseSyntax ||
            MigrationSyntax.UserDocument(solution, parseSyntax.SyntaxTree) is not { } parseDocument)
            return null;

        var plans = new Dictionary<DocumentId, DocumentPlan>();
        var validate = "Validate";
        var suffix = 2;
        while (!type.GetMembers(validate).IsEmpty)
            validate = "Validate" + suffix++;

        Plan(plans, parseDocument).Renames[parseSyntax.Identifier.SpanStart] = validate;
        Plan(plans, parseDocument).Parse = (parseSyntax.Span, await NewParseAsync(parseDocument, parseSyntax, type, parse, result, validate, cancellationToken).ConfigureAwait(false));
        await RenameReferencesAsync(solution, parse, validate, plans, cancellationToken).ConfigureAwait(false);

        foreach (var (syntax, document) in declarations)
        {
            var model = (await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false))!;
            var plan = Plan(plans, document);
            plan.Declarations.Add(syntax.Span);
            plan.Attributes.UnionWith(syntax.AttributeLists.SelectMany(list => list.Attributes)
                .Where(attribute => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(attribute, cancellationToken).Symbol?.ContainingType?.OriginalDefinition, recordForm))
                .Select(attribute => attribute.Span));
        }

        foreach (var document in MigrationSyntax.DependentDocuments(solution, declarations[0].Document.Project.Id))
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var copies = root!.DescendantNodes().OfType<WithExpressionSyntax>().ToArray();
            var creates = root.DescendantNodes().OfType<IdentifierNameSyntax>().Where(name => name.Identifier.ValueText == CreateName).ToArray();
            if (copies.Length == 0 && creates.Length == 0)
                continue;

            var model = (await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false))!;
            var plan = Plan(plans, document);
            plan.Copies.AddRange(copies
                .Where(copy => MigrationSyntax.Same(model.GetTypeInfo(copy.Expression, cancellationToken).Type, type))
                .Select(copy => copy.Span));
            foreach (var create in creates.Where(name => IsRemovedCreate(name, type, model, cancellationToken)))
                plan.Renames[create.Identifier.SpanStart] = ValueObjectContract.ParseName;
        }

        foreach (var entry in plans)
        {
            var document = solution.GetDocument(entry.Key)!;
            var root = (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
            solution = solution.WithDocumentSyntaxRoot(entry.Key, entry.Value.Apply(root));
        }

        return solution;
    }

    /// <summary>0.6.0 より前の generator が旧い形に生成した自身の型に包む method の名前</summary>
    private const string CreateName = "Create";

    /// <summary>旧い形の generator の Create の呼び出しかの判定</summary>
    /// <param name="name">Create という名前</param>
    /// <param name="type">[ValueObject&lt;T&gt;] の record</param>
    /// <param name="model">名前の文書の semantic model</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>解決できない名前で型の名前で修飾されるか修飾が無く型の中にあるときの true</returns>
    private static bool IsRemovedCreate(IdentifierNameSyntax name, INamedTypeSymbol type, SemanticModel model, CancellationToken cancellationToken)
    {
        if (model.GetSymbolInfo(name, cancellationToken) is not { Symbol: null, CandidateSymbols.IsEmpty: true })
            return false;

        if (name.Parent is MemberAccessExpressionSyntax access && access.Name == name)
            return MigrationSyntax.Same(model.GetSymbolInfo(access.Expression, cancellationToken).Symbol as ITypeSymbol, type);

        if (name.Parent is MemberAccessExpressionSyntax or QualifiedNameSyntax or MemberBindingExpressionSyntax)
            return false;

        for (var container = model.GetEnclosingSymbol(name.SpanStart, cancellationToken)?.ContainingType; container is not null; container = container.ContainingType)
        {
            if (MigrationSyntax.Same(container, type))
                return true;
        }

        return false;
    }

    /// <summary>旧い形の Parse の取得</summary>
    /// <param name="type">[ValueObject&lt;T&gt;] の record</param>
    /// <param name="underlying">基底値の型</param>
    /// <param name="result">Result の定義</param>
    /// <returns>基底値を受け取り Result&lt;基底値, 失敗&gt; を返す private static の Parse
    /// 無いときの null</returns>
    private static IMethodSymbol? OldParse(INamedTypeSymbol type, ITypeSymbol underlying, INamedTypeSymbol result) =>
        type.GetMembers(ValueObjectContract.ParseName).OfType<IMethodSymbol>().FirstOrDefault(method =>
            method is { IsStatic: true, Arity: 0, DeclaredAccessibility: Accessibility.Private, Parameters.Length: 1, ReturnType: INamedTypeSymbol returned } &&
            method.Parameters[0].RefKind == RefKind.None &&
            SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, underlying) &&
            SymbolEqualityComparer.Default.Equals(returned.OriginalDefinition, result) &&
            SymbolEqualityComparer.Default.Equals(returned.TypeArguments[0], underlying) &&
            method.DeclaringSyntaxReferences.Length == 1);

    /// <summary>旧い Parse の検証の結果を自身の型に包む Parse の宣言</summary>
    /// <param name="document">旧い Parse の文書</param>
    /// <param name="syntax">旧い Parse の宣言</param>
    /// <param name="type">値オブジェクトの型</param>
    /// <param name="parse">旧い Parse</param>
    /// <param name="result">Result の定義</param>
    /// <param name="validate">旧い Parse の新しい名前</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>旧い Parse の位置で読める名前で書いた宣言</returns>
    private static async Task<MemberDeclarationSyntax> NewParseAsync(
        Document document, MethodDeclarationSyntax syntax, INamedTypeSymbol type, IMethodSymbol parse, INamedTypeSymbol result, string validate, CancellationToken cancellationToken)
    {
        var model = (await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false))!;
        var position = syntax.SpanStart;
        var returned = (INamedTypeSymbol)parse.ReturnType;
        var map = model.LookupSymbols(position, returned, "Map", includeReducedExtensionMethods: true)
            .Any(symbol => symbol is IMethodSymbol { ReducedFrom.ContainingType.Name: "ResultMapping" });
        var names = new ParseNames(
            result.Construct(type, returned.TypeArguments[1]).ToMinimalDisplayString(model, position),
            parse.Parameters[0].Type.ToMinimalDisplayString(model, position),
            type.ToMinimalDisplayString(model, position),
            validate,
            !map);
        var documented = syntax.GetLeadingTrivia().Any(trivia => trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia));
        return ValueObjectClassDeclaration.Parse(names, MigrationSyntax.Indent(syntax.GetLeadingTrivia()), MigrationSyntax.EndOfLine(syntax.Parent!), documented);
    }

    /// <summary>利用者が書いた文書の method の参照の名前の書き換えの登録</summary>
    /// <param name="solution">solution</param>
    /// <param name="method">参照される method</param>
    /// <param name="name">新しい名前</param>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>登録の完了</returns>
    private static async Task RenameReferencesAsync(Solution solution, IMethodSymbol method, string name, Dictionary<DocumentId, DocumentPlan> plans, CancellationToken cancellationToken)
    {
        var references = await SymbolFinder.FindReferencesAsync(method, solution, cancellationToken).ConfigureAwait(false);
        foreach (var location in references.SelectMany(reference => reference.Locations).Select(found => found.Location))
        {
            if (MigrationSyntax.UserDocument(solution, location.SourceTree) is { } document)
                Plan(plans, document).Renames[location.SourceSpan.Start] = name;
        }
    }

    /// <summary>文書の書き換えの計画の取得</summary>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="document">文書</param>
    /// <returns>文書の計画
    /// 無いときに足した空の計画</returns>
    private static DocumentPlan Plan(Dictionary<DocumentId, DocumentPlan> plans, Document document)
    {
        if (!plans.TryGetValue(document.Id, out var plan))
        {
            plan = new DocumentPlan();
            plans.Add(document.Id, plan);
        }

        return plan;
    }
}
