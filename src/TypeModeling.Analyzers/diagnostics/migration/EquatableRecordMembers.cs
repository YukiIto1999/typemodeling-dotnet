using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>record にしたときの等価・表示・compile の結果への member ごとの影響の判定</summary>
internal static class EquatableRecordMembers
{
    /// <summary>record が合成し利用者が同じ署名で宣言できない member の名前</summary>
    private static readonly ImmutableHashSet<string> Synthesized =
    [
        "EqualityContract",
        "PrintMembers",
        "Deconstruct",
        "<Clone>$",
    ];

    /// <summary>位置引数にする状態の property かの判定</summary>
    /// <param name="property">property</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>初期化子の無い public で get だけの instance の自動実装の property なら true</returns>
    internal static bool IsState(IPropertySymbol property, CancellationToken cancellationToken) =>
        property
            is {
                IsStatic: false,
                IsIndexer: false,
                IsVirtual: false,
                IsOverride: false,
                IsAbstract: false,
                SetMethod: null,
                RefKind: RefKind.None,
                DeclaredAccessibility: Accessibility.Public,
                ExplicitInterfaceImplementations.IsEmpty: true,
                DeclaringSyntaxReferences.Length: 1
            }
        && property.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken)
            is PropertyDeclarationSyntax
            {
                Initializer: null,
                ExpressionBody: null,
                AccessorList.Accessors: { Count: 1 } accessors,
            }
        && accessors[0] is { Body: null, ExpressionBody: null, Modifiers.Count: 0 }
        && accessors[0].IsKind(SyntaxKind.GetAccessorDeclaration);

    /// <summary>record にすると意味か compile の結果が変わる member かの判定</summary>
    /// <param name="member">利用者が書いた member</param>
    /// <param name="type">型</param>
    /// <returns>instance の event・record が合成する member と同じ名前の member・利用者が書いた等価の member・自身の型だけを受け取るコンストラクタなら true</returns>
    /// <remarks>状態でない instance の field と自動実装の property の暗黙の field を含む field の判定による除外</remarks>
    internal static bool Conflicts(ISymbol member, INamedTypeSymbol type) =>
        member switch
        {
            _ when Synthesized.Contains(member.Name) => true,
            IEventSymbol { IsStatic: false } => true,
            IMethodSymbol { Name: "Equals", Parameters.Length: 1 } equals => IsSelfOrBase(
                equals.Parameters[0].Type,
                type
            ),
            IMethodSymbol { MethodKind: MethodKind.Constructor, Parameters.Length: 1 } copy =>
                SymbolEqualityComparer.Default.Equals(copy.Parameters[0].Type, type),
            IMethodSymbol
            {
                MethodKind: MethodKind.UserDefinedOperator,
                Name: "op_Equality" or "op_Inequality"
            } => true,
            _ => false,
        };

    /// <summary>自身か基底の型かの判定</summary>
    /// <param name="candidate">判定する型</param>
    /// <param name="type">型</param>
    /// <returns>型の自身か基底の型の並びにあれば true</returns>
    private static bool IsSelfOrBase(ITypeSymbol candidate, INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(candidate, current))
                return true;
        }

        return false;
    }

    /// <summary>表示の順が書き換えで変わらないかの判定</summary>
    /// <param name="members">利用者が書いた member</param>
    /// <param name="properties">状態の property</param>
    /// <returns>表示に出る状態でない member がどれも最後の状態の property より後に宣言されていれば true</returns>
    internal static bool PrintsStateFirst(
        IEnumerable<ISymbol> members,
        ImmutableArray<IPropertySymbol> properties
    ) =>
        properties.IsEmpty
        || !members.Any(member =>
            IsPrinted(member)
            && !properties.Contains(member, SymbolEqualityComparer.Default)
            && member.Locations[0].SourceSpan.Start
                < properties.Max(property => property.Locations[0].SourceSpan.Start)
        );

    /// <summary>表示に出る property かの判定</summary>
    /// <param name="member">利用者が書いた member</param>
    /// <returns>読み取れる公開の instance の property なら true</returns>
    internal static bool IsPrinted(ISymbol member) =>
        member
            is IPropertySymbol
            {
                IsStatic: false,
                IsIndexer: false,
                DeclaredAccessibility: Accessibility.Public,
                GetMethod.DeclaredAccessibility: Accessibility.Public
            };
}
