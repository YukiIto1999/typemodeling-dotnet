using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>引数を property に順に代入するだけの record の位置引数に置き換えられるコンストラクタの判定</summary>
internal static class EquatableRecordConstructor
{
    /// <summary>利用者が書いた member から選ぶ位置引数に置き換えられるコンストラクタの宣言</summary>
    /// <param name="members">利用者が書いた member</param>
    /// <param name="properties">宣言の順の状態の property</param>
    /// <param name="type">型</param>
    /// <param name="compilation">型の compilation</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>唯一のコンストラクタが引数を property に順に代入するだけのときの宣言
    /// 位置引数にする property が無いか record の init を使えないか置き換えられないときの null</returns>
    internal static ConstructorDeclarationSyntax? Find(
        ImmutableArray<ISymbol> members,
        ImmutableArray<IPropertySymbol> properties,
        INamedTypeSymbol type,
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        var constructors = members
            .OfType<IMethodSymbol>()
            .Where(method => method.MethodKind == MethodKind.Constructor)
            .ToArray();
        return properties.IsEmpty || constructors.Length != 1 || !HasExternalInit(compilation)
            ? null
            : Assigns(constructors[0], properties, type, compilation, cancellationToken);
    }

    /// <summary>record の init の accessor が要る IsExternalInit を使えるかの判定</summary>
    /// <param name="compilation">型の compilation</param>
    /// <returns>IsExternalInit が解決でき compilation から見えれば true</returns>
    private static bool HasExternalInit(Compilation compilation) =>
        compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.IsExternalInit")
            is { } init
        && compilation.IsSymbolAccessibleWithin(init, compilation.Assembly);

    /// <summary>位置引数に置き換えられるコンストラクタの宣言の取得</summary>
    /// <param name="constructor">利用者が書いた唯一の instance コンストラクタ</param>
    /// <param name="properties">宣言の順の状態の property</param>
    /// <param name="type">型</param>
    /// <param name="compilation">型の compilation</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>属性と初期化子を持たない public のコンストラクタで i 番目の文が i 番目の引数を i 番目の property に代入するなら宣言
    /// 他は null</returns>
    private static ConstructorDeclarationSyntax? Assigns(
        IMethodSymbol constructor,
        ImmutableArray<IPropertySymbol> properties,
        INamedTypeSymbol type,
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        if (
            constructor
                is not {
                    IsStatic: false,
                    DeclaredAccessibility: Accessibility.Public,
                    DeclaringSyntaxReferences.Length: 1
                }
            || constructor.Parameters.Length != properties.Length
            || constructor.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken)
                is not ConstructorDeclarationSyntax
                {
                    Initializer: null,
                    AttributeLists.Count: 0,
                    Modifiers.Count: 1
                } syntax
            || (
                properties.Length == 1
                && SymbolEqualityComparer.Default.Equals(properties[0].Type, type)
            )
        )
            return null;

        for (var index = 0; index < properties.Length; index++)
        {
            var parameter = constructor.Parameters[index];
            if (
                parameter.RefKind != RefKind.None
                || parameter.IsParams
                || !SymbolEqualityComparer.Default.Equals(parameter.Type, properties[index].Type)
            )
                return null;
        }

        var assignments = Statements(syntax).ToArray();
        if (
            assignments.Length != properties.Length
            || assignments.Any(assignment => assignment is null)
        )
            return null;

        var model = compilation.GetSemanticModel(syntax.SyntaxTree);
        for (var index = 0; index < properties.Length; index++)
        {
            var assignment = assignments[index]!;
            if (
                !SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(assignment.Left, cancellationToken).Symbol,
                    properties[index]
                )
                || assignment.Right is not IdentifierNameSyntax
                || !SymbolEqualityComparer.Default.Equals(
                    model.GetSymbolInfo(assignment.Right, cancellationToken).Symbol,
                    constructor.Parameters[index]
                )
            )
                return null;
        }

        return syntax;
    }

    /// <summary>コンストラクタの本体の文の property への単純な代入</summary>
    /// <param name="syntax">コンストラクタの宣言</param>
    /// <returns>文ごとの左辺が名前か this の member の単純な代入
    /// 他の文は null</returns>
    private static IEnumerable<AssignmentExpressionSyntax?> Statements(
        ConstructorDeclarationSyntax syntax
    )
    {
        IEnumerable<ExpressionSyntax?> expressions = syntax.ExpressionBody is { } body
            ? [body.Expression]
            : syntax.Body?.Statements.Select(statement =>
                (statement as ExpressionStatementSyntax)?.Expression
            ) ?? [];
        return expressions.Select(expression =>
            expression
                is AssignmentExpressionSyntax
                {
                    Left: IdentifierNameSyntax
                        or MemberAccessExpressionSyntax
                        {
                            Expression: ThisExpressionSyntax,
                            Name: IdentifierNameSyntax
                        },
                } assignment
            && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                ? assignment
                : null
        );
    }
}
