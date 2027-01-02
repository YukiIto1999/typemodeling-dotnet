using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using TypeModeling.Analyzers.Facts;
using TypeModeling.CodeFixes.Migration;

namespace TypeModeling.CodeFixes.ValueObject;

/// <summary>旧い形の Parse の Validate への改名と新しい形の Parse の追加</summary>
public sealed partial class MigrateValueObjectRecordFormFix
{
    /// <summary>旧い形の Parse の取得</summary>
    /// <param name="type">[ValueObject&lt;T&gt;] の record</param>
    /// <param name="underlying">基底値の型</param>
    /// <param name="result">Result の定義</param>
    /// <returns>基底値を受け取り <c>Result&lt;基底値, 失敗&gt;</c> を返す private static の Parse
    /// 無いときの null</returns>
    private static IMethodSymbol? OldParse(
        INamedTypeSymbol type,
        ITypeSymbol underlying,
        INamedTypeSymbol result
    ) =>
        type.GetMembers(ValueObjectContract.ParseName)
            .OfType<IMethodSymbol>()
            .FirstOrDefault(method =>
                method
                    is {
                        IsStatic: true,
                        Arity: 0,
                        DeclaredAccessibility: Accessibility.Private,
                        Parameters.Length: 1,
                        ReturnType: INamedTypeSymbol returned
                    }
                && method.Parameters[0].RefKind == RefKind.None
                && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, underlying)
                && SymbolEqualityComparer.Default.Equals(returned.OriginalDefinition, result)
                && SymbolEqualityComparer.Default.Equals(returned.TypeArguments[0], underlying)
                && method.DeclaringSyntaxReferences.Length == 1
            );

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
        Document document,
        MethodDeclarationSyntax syntax,
        INamedTypeSymbol type,
        IMethodSymbol parse,
        INamedTypeSymbol result,
        string validate,
        CancellationToken cancellationToken
    )
    {
        var model = (
            await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false)
        )!;
        var position = syntax.SpanStart;
        var returned = (INamedTypeSymbol)parse.ReturnType;
        var map = model
            .LookupSymbols(position, returned, "Map", includeReducedExtensionMethods: true)
            .Any(symbol =>
                symbol is IMethodSymbol { ReducedFrom.ContainingType.Name: "ResultMapping" }
            );
        var names = new ParseNames(
            result
                .Construct(type, returned.TypeArguments[1])
                .ToMinimalDisplayString(model, position),
            parse.Parameters[0].Type.ToMinimalDisplayString(model, position),
            type.ToMinimalDisplayString(model, position),
            validate,
            !map
        );
        var documented = syntax
            .GetLeadingTrivia()
            .Any(trivia => trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia));
        return ValueObjectClassDeclaration.Parse(
            names,
            MigrationSyntax.Indent(syntax.GetLeadingTrivia()),
            MigrationSyntax.EndOfLine(syntax.Parent!),
            documented
        );
    }

    /// <summary>利用者が書いた文書の method の参照の名前の書き換えの登録</summary>
    /// <param name="solution">solution</param>
    /// <param name="method">参照される method</param>
    /// <param name="name">新しい名前</param>
    /// <param name="plans">文書ごとの書き換えの計画</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>登録の完了</returns>
    private static async Task RenameReferencesAsync(
        Solution solution,
        IMethodSymbol method,
        string name,
        Dictionary<DocumentId, DocumentPlan> plans,
        CancellationToken cancellationToken
    )
    {
        var references = await SymbolFinder
            .FindReferencesAsync(method, solution, cancellationToken)
            .ConfigureAwait(false);
        foreach (
            var location in references
                .SelectMany(reference => reference.Locations)
                .Select(found => found.Location)
        )
        {
            if (MigrationSyntax.UserDocument(solution, location.SourceTree) is { } document)
                Plan(plans, document).Renames[location.SourceSpan.Start] = name;
        }
    }
}
