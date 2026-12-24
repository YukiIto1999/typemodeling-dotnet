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
[
    ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateValueObjectRecordFormFix)),
    Shared
]
public sealed partial class MigrateValueObjectRecordFormFix : TypeMigrationFix
{
    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD305"];

    /// <summary>書き換えの一文</summary>
    protected override string Title =>
        "[ValueObject<T>] の record を [ValueObject] の sealed partial class に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    protected override string EquivalenceKey => "TypeModeling.MigrateValueObjectRecordForm";

    /// <summary>利用者の文書にある record の宣言</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="type">[ValueObject&lt;T&gt;] の record</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>宣言と文書の組
    /// 位置引数を持つ宣言があるときの null</returns>
    private static async Task<List<(
        RecordDeclarationSyntax Syntax,
        Document Document
    )>?> RecordDeclarationsAsync(
        Solution solution,
        INamedTypeSymbol type,
        CancellationToken cancellationToken
    )
    {
        var declarations = new List<(RecordDeclarationSyntax Syntax, Document Document)>();
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (MigrationSyntax.UserDocument(solution, reference.SyntaxTree) is not { } owner)
                continue;

            if (
                await reference.GetSyntaxAsync(cancellationToken).ConfigureAwait(false)
                is not RecordDeclarationSyntax { ParameterList: null } record
            )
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
    protected override async Task<Solution?> MigrateAsync(
        Solution solution,
        INamedTypeSymbol type,
        CancellationToken cancellationToken
    )
    {
        if (
            await RecordDeclarationsAsync(solution, type, cancellationToken).ConfigureAwait(false)
            is not { Count: > 0 } declarations
        )
            return null;

        var compilation = (
            await declarations[0]
                .Document.Project.GetCompilationAsync(cancellationToken)
                .ConfigureAwait(false)
        )!;
        var recordForm = compilation.GetTypeByMetadataName(
            ValueObjectContract.RecordFormAttributeMetadataName
        );
        var result = compilation.GetTypeByMetadataName(ValueObjectContract.ResultMetadataName);
        if (
            recordForm is null
            || result is null
            || ValueObjectContract.Marker(type, recordForm) is not { } marker
            || OldParse(type, marker.Underlying, result) is not { } parse
            || await parse
                .DeclaringSyntaxReferences[0]
                .GetSyntaxAsync(cancellationToken)
                .ConfigureAwait(false)
                is not MethodDeclarationSyntax parseSyntax
            || MigrationSyntax.UserDocument(solution, parseSyntax.SyntaxTree)
                is not { } parseDocument
        )
            return null;

        var plans = new Dictionary<DocumentId, DocumentPlan>();
        var validate = ValidateName(type);
        Plan(plans, parseDocument).Renames[parseSyntax.Identifier.SpanStart] = validate;
        Plan(plans, parseDocument).Parse = (
            parseSyntax.Span,
            await NewParseAsync(
                    parseDocument,
                    parseSyntax,
                    type,
                    parse,
                    result,
                    validate,
                    cancellationToken
                )
                .ConfigureAwait(false)
        );
        await RenameReferencesAsync(solution, parse, validate, plans, cancellationToken)
            .ConfigureAwait(false);
        await PlanDeclarationsAsync(declarations, recordForm, plans, cancellationToken)
            .ConfigureAwait(false);
        await PlanUsesAsync(
                solution,
                type,
                declarations[0].Document.Project.Id,
                plans,
                cancellationToken
            )
            .ConfigureAwait(false);
        return await ApplyAsync(solution, plans, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>旧い Parse の新しい名前</summary>
    /// <param name="type">[ValueObject&lt;T&gt;] の record</param>
    /// <returns>型の member と重ならない Validate か Validate に 2 からの番号を付けた名前</returns>
    private static string ValidateName(INamedTypeSymbol type)
    {
        var validate = "Validate";
        var suffix = 2;
        while (!type.GetMembers(validate).IsEmpty)
            validate = "Validate" + suffix++;

        return validate;
    }

    /// <summary>record の宣言の書き換えと外す [ValueObject&lt;T&gt;] の属性の登録</summary>
    /// <param name="declarations">利用者の文書にある record の宣言と文書の組</param>
    /// <param name="recordForm">[ValueObject&lt;T&gt;] の属性の定義</param>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>登録の完了</returns>
    private static async Task PlanDeclarationsAsync(
        List<(RecordDeclarationSyntax Syntax, Document Document)> declarations,
        INamedTypeSymbol recordForm,
        Dictionary<DocumentId, DocumentPlan> plans,
        CancellationToken cancellationToken
    )
    {
        foreach (var (syntax, document) in declarations)
        {
            var model = (
                await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false)
            )!;
            var plan = Plan(plans, document);
            plan.Declarations.Add(syntax.Span);
            plan.Attributes.UnionWith(
                syntax
                    .AttributeLists.SelectMany(list => list.Attributes)
                    .Where(attribute =>
                        SymbolEqualityComparer.Default.Equals(
                            model
                                .GetSymbolInfo(attribute, cancellationToken)
                                .Symbol?.ContainingType?.OriginalDefinition,
                            recordForm
                        )
                    )
                    .Select(attribute => attribute.Span)
            );
        }
    }

    /// <summary>文書ごとの書き換えの計画の solution への適用</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>計画の文書の構文木を書き換えた solution</returns>
    private static async Task<Solution> ApplyAsync(
        Solution solution,
        Dictionary<DocumentId, DocumentPlan> plans,
        CancellationToken cancellationToken
    )
    {
        foreach (var entry in plans)
        {
            var document = solution.GetDocument(entry.Key)!;
            var root = (
                await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false)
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
