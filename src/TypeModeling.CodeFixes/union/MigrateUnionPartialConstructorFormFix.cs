using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary>撤去した partial コンストラクタの case の宣言の同じ union になる形への書き換え</summary>
/// <remarks>
/// 型ごとの全ての case の宣言の一度での書き換え
/// <c>public partial Pet(Cat value);</c> から <c>partial void Case(Cat value);</c> への書き換え
/// 属性と前後の trivia の保持
/// method に付けられない属性(<c>JsonConstructor</c> など)を持つ case のコンストラクタがある型の扱い
/// 理由: 属性のコンストラクタへの保持
/// 型全体の利用者が member を書く union の型(Union.CustomUnion の形)への書き換え
/// case のコンストラクタは partial を外して Value に代入する本体を持つ形
/// 同じ型の partial void Case の宣言は属性を保った公開のコンストラクタ
/// 型は Value と IUnion の実装を持つ形
/// C# 15 より前の版での生成の形と同じ case 型からの暗黙の変換
/// コンストラクタに付けられない属性を持つ partial void Case の宣言がある型の書き換えの省略
/// 理由: 属性の保持の不能
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MigrateUnionPartialConstructorFormFix)), Shared]
public sealed class MigrateUnionPartialConstructorFormFix : TypeMigrationFix
{
    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD304"];

    /// <summary>書き換えの一文</summary>
    protected override string Title => "partial コンストラクタの case を partial void Case の宣言に書き換える(method に付けられない属性を持つ型は、コンストラクタを保つ union の型にする)";

    /// <summary>書き換えの equivalence key</summary>
    protected override string EquivalenceKey => "TypeModeling.MigrateUnionPartialConstructorForm";

    /// <summary>診断の位置の case のコンストラクタの union 型</summary>
    /// <param name="document">診断の文書</param>
    /// <param name="span">診断の位置</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>union 型
    /// 位置が書き換えられる case のコンストラクタでないときの null</returns>
    protected override async Task<INamedTypeSymbol?> DiagnosedTypeAsync(Document document, TextSpan span, CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root?.FindNode(span).FirstAncestorOrSelf<ConstructorDeclarationSyntax>() is not { } constructor || !IsCaseConstructor(constructor))
            return null;

        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        return model?.GetDeclaredSymbol(constructor, cancellationToken)?.ContainingType;
    }

    /// <summary>型の全ての case の宣言の書き換え</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="type">union 型</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>case のコンストラクタを Case の宣言にするか型を union の型にした solution
    /// 属性を保てないときの null</returns>
    protected override async Task<Solution?> MigrateAsync(Solution solution, INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var constructors = CaseConstructors(type, cancellationToken);
        if (constructors.IsEmpty || solution.GetDocument(constructors[0].SyntaxTree)?.Project is not { } project ||
            await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false) is not { } compilation)
            return null;

        if (constructors.All(constructor => AttributesApply(constructor, System.AttributeTargets.Method, compilation, cancellationToken)))
            return await CaseMethodsAsync(solution, constructors.Where(IsCaseConstructor), cancellationToken).ConfigureAwait(false);

        var methods = CaseMethods(type, cancellationToken);
        return constructors.All(IsCaseConstructor) && methods.All(method => AttributesApply(method, System.AttributeTargets.Constructor, compilation, cancellationToken))
            ? await UnionCustomForm.RewriteAsync(solution, type, constructors, methods, cancellationToken).ConfigureAwait(false)
            : null;
    }

    /// <summary>case のコンストラクタの partial void Case の宣言への書き換え</summary>
    /// <param name="solution">書き換える solution</param>
    /// <param name="constructors">書き換える case のコンストラクタ</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>宣言の文書ごとにコンストラクタを置き換えた solution</returns>
    private static async Task<Solution> CaseMethodsAsync(Solution solution, System.Collections.Generic.IEnumerable<ConstructorDeclarationSyntax> constructors, CancellationToken cancellationToken)
    {
        var migrated = solution;
        foreach (var inTree in constructors.GroupBy(constructor => constructor.SyntaxTree))
        {
            if (solution.GetDocument(inTree.Key) is { } document)
                migrated = migrated.WithDocumentSyntaxRoot(
                    document.Id,
                    (await inTree.Key.GetRootAsync(cancellationToken).ConfigureAwait(false)).ReplaceNodes(inTree, (original, _) => CaseMethod(original)));
        }

        return migrated;
    }

    /// <summary>union の case 型を宣言する partial コンストラクタ</summary>
    /// <param name="type">union 型</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>引数を一つだけ持つ partial コンストラクタの定義の宣言</returns>
    private static ImmutableArray<ConstructorDeclarationSyntax> CaseConstructors(INamedTypeSymbol type, CancellationToken cancellationToken) =>
        [.. UnionPartialConstructorFormAnalyzer.CaseConstructors(type)
            .Select(constructor => constructor.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken))
            .OfType<ConstructorDeclarationSyntax>()];

    /// <summary>同じ型の partial void Case の宣言</summary>
    /// <param name="type">union 型</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>利用者が書いた case 型を宣言する partial method の宣言</returns>
    private static ImmutableArray<MethodDeclarationSyntax> CaseMethods(INamedTypeSymbol type, CancellationToken cancellationToken) =>
        [.. UnionPartialConstructorFormAnalyzer.CaseMethods(type)
            .Select(method => method.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken))
            .OfType<MethodDeclarationSyntax>()];

    /// <summary>書き換えられる case のコンストラクタかの判定</summary>
    /// <param name="constructor">コンストラクタの宣言</param>
    /// <returns>引数一つが値渡しか in で本体の無い宣言のときの true</returns>
    private static bool IsCaseConstructor(ConstructorDeclarationSyntax constructor) =>
        constructor is { ParameterList.Parameters.Count: 1, Body: null, ExpressionBody: null } &&
        constructor.ParameterList.Parameters[0].Modifiers.All(modifier => modifier.IsKind(SyntaxKind.InKeyword));

    /// <summary>宣言の属性を全て書き換え先の宣言に付けられるかの判定</summary>
    /// <param name="member">コンストラクタか partial void Case の宣言</param>
    /// <param name="target">書き換え先の宣言の属性の対象</param>
    /// <param name="compilation">宣言の project の compilation</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>対象の指定(<c>return:</c> など)が無く全ての属性を対象に付けられるなら true</returns>
    private static bool AttributesApply(MemberDeclarationSyntax member, System.AttributeTargets target, Compilation compilation, CancellationToken cancellationToken)
    {
        if (member.AttributeLists.Count == 0)
            return true;

        var model = compilation.GetSemanticModel(member.SyntaxTree);
        return member.AttributeLists.All(list => list.Target is null) && member.AttributeLists
            .SelectMany(list => list.Attributes)
            .All(attribute => AppliesTo(model.GetSymbolInfo(attribute, cancellationToken).Symbol?.ContainingType, target));
    }

    /// <summary>属性を対象に付けられるかの判定</summary>
    /// <param name="attribute">属性の型
    /// 解決できないときの null</param>
    /// <param name="target">属性の対象</param>
    /// <returns>AttributeUsage の対象(無ければ基底の型のもの・どれにも無ければ全て)が対象を含むときの true</returns>
    private static bool AppliesTo(INamedTypeSymbol? attribute, System.AttributeTargets target)
    {
        if (attribute is null)
            return false;

        for (var type = attribute; type is not null; type = type.BaseType)
        {
            var usage = type.GetAttributes().FirstOrDefault(data =>
                data.AttributeClass is { Name: nameof(System.AttributeUsageAttribute), ContainingNamespace: { Name: nameof(System), ContainingNamespace.IsGlobalNamespace: true } });
            if (usage is { ConstructorArguments.Length: > 0 } && usage.ConstructorArguments[0].Value is int targets)
                return ((System.AttributeTargets)targets & target) != 0;
        }

        return true;
    }

    /// <summary>コンストラクタと同じ引数の partial void Case の宣言</summary>
    /// <param name="constructor">case 型を宣言する partial コンストラクタ</param>
    /// <returns>属性と前後の trivia を保った partial method の宣言</returns>
    private static MethodDeclarationSyntax CaseMethod(ConstructorDeclarationSyntax constructor) =>
        SyntaxFactory.MethodDeclaration(
                constructor.AttributeLists,
                SyntaxFactory.TokenList(
                    SyntaxFactory.Token(
                        constructor.AttributeLists.Count > 0 ? constructor.Modifiers[0].LeadingTrivia : default,
                        SyntaxKind.PartialKeyword,
                        SyntaxFactory.TriviaList(SyntaxFactory.Space))),
                SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)).WithTrailingTrivia(SyntaxFactory.Space),
                explicitInterfaceSpecifier: null,
                SyntaxFactory.Identifier("Case"),
                typeParameterList: null,
                constructor.ParameterList,
                constraintClauses: default,
                body: null,
                expressionBody: null,
                constructor.SemicolonToken)
            .WithLeadingTrivia(constructor.GetLeadingTrivia());
}
