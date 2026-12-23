using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;
using DerivationFacts = TypeModeling.Analyzers.Facts.Derivation;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>位置引数の sealed record に書き換えられる [Equatable] の class の宣言</summary>
/// <param name="Declaration">利用者が書いた唯一の宣言</param>
/// <param name="Properties">位置引数にする宣言の順の get だけの自動実装の property</param>
/// <param name="Constructor">引数を property に順に代入するだけのコンストラクタ</param>
public sealed record EquatableRecordCandidate(
    ClassDeclarationSyntax Declaration,
    ImmutableArray<IPropertySymbol> Properties,
    ConstructorDeclarationSyntax Constructor
);

/// <summary>[Equatable] の class が等価・表示・複製を保って位置引数の sealed record に書き換えられるかの判定</summary>
/// <remarks>
/// instance の field の全てを EqualityComparer で比べる generator の等価と同じ record の等価
/// 位置引数の property を先に並べる表示
/// 位置引数でない公開の property が状態の property より前にあるときの順の変化
/// </remarks>
public static class EquatableRecordShape
{
    /// <summary>record が合成し利用者が同じ署名で宣言できない member の名前</summary>
    private static readonly ImmutableHashSet<string> Synthesized =
    [
        "EqualityContract",
        "PrintMembers",
        "Deconstruct",
        "<Clone>$",
    ];

    /// <summary>書き換えられる宣言の取得</summary>
    /// <param name="type">型</param>
    /// <param name="compilation">型の compilation</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>書き換えられる宣言
    /// 書き換えで意味か compile の結果が変わる型なら null</returns>
    public static EquatableRecordCandidate? Candidate(
        INamedTypeSymbol type,
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        if (
            type
                is not {
                    TypeKind: TypeKind.Class,
                    IsStatic: false,
                    BaseType.SpecialType: SpecialType.System_Object
                }
            || !DerivationFacts.Has(type, ValueObjectContract.EquatableAttributeMetadataName)
            || DerivationFacts.IsValueObject(type)
            || !DerivationFacts.GeneratesEquality(type)
            || !HasExternalInit(compilation)
        )
            return null;

        var declarations = type
            .DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken))
            .Where(syntax => !IsGenerated(syntax.SyntaxTree))
            .ToArray();
        if (
            declarations.Length != 1
            || declarations[0] is not ClassDeclarationSyntax { ParameterList: null } declaration
            || ((CSharpParseOptions)declaration.SyntaxTree.Options).LanguageVersion
                < LanguageVersion.CSharp9
        )
            return null;

        var members = type.GetMembers()
            .Where(member => !member.IsImplicitlyDeclared && !IsGenerated(member))
            .ToArray();
        var properties = members
            .OfType<IPropertySymbol>()
            .Where(property => IsState(property, cancellationToken))
            .ToImmutableArray();
        var constructors = members
            .OfType<IMethodSymbol>()
            .Where(method => method.MethodKind == MethodKind.Constructor)
            .ToArray();
        if (
            properties.IsEmpty
            || constructors.Length != 1
            || !DerivationFacts
                .Fields(type)
                .All(field =>
                    field.AssociatedSymbol is IPropertySymbol property
                    && properties.Contains(property, SymbolEqualityComparer.Default)
                )
            || members.Any(member => Conflicts(member, type))
            || !PrintsStateFirst(members, properties)
        )
            return null;

        return
            EquatableRecordConstructor.Assigns(
                constructors[0],
                properties,
                type,
                compilation,
                cancellationToken
            )
                is { } constructor
            ? new EquatableRecordCandidate(declaration, properties, constructor)
            : null;
    }

    /// <summary>record の init の accessor が要る IsExternalInit を使えるかの判定</summary>
    /// <param name="compilation">型の compilation</param>
    /// <returns>IsExternalInit が解決でき compilation から見えれば true</returns>
    private static bool HasExternalInit(Compilation compilation) =>
        compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.IsExternalInit")
            is { } init
        && compilation.IsSymbolAccessibleWithin(init, compilation.Assembly);

    /// <summary>generator の出力した構文木かの判定</summary>
    /// <param name="tree">構文木</param>
    /// <returns>先頭の comment が auto-generated の印なら true</returns>
    public static bool IsGenerated(SyntaxTree tree) =>
        tree.GetRoot()
            .GetLeadingTrivia()
            .Any(trivia => trivia.ToString().Contains("<auto-generated"));

    /// <summary>generator が出力した member かの判定</summary>
    /// <param name="member">member</param>
    /// <returns>全ての宣言が generator の出力の構文木にあれば true</returns>
    private static bool IsGenerated(ISymbol member) =>
        member.DeclaringSyntaxReferences.All(reference => IsGenerated(reference.SyntaxTree));

    /// <summary>位置引数にする状態の property かの判定</summary>
    /// <param name="property">property</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>初期化子の無い public で get だけの instance の自動実装の property なら true</returns>
    private static bool IsState(IPropertySymbol property, CancellationToken cancellationToken) =>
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
    /// <returns>instance の event・record が合成する member と同じ名前の member・利用者が書いた等価の member なら true</returns>
    /// <remarks>状態でない instance の field と自動実装の property の暗黙の field を含む field の判定による除外</remarks>
    private static bool Conflicts(ISymbol member, INamedTypeSymbol type) =>
        member switch
        {
            _ when Synthesized.Contains(member.Name) => true,
            IEventSymbol { IsStatic: false } => true,
            IMethodSymbol { Name: "Equals", Parameters.Length: 1 } equals => equals
                .Parameters[0]
                .Type
                .SpecialType == SpecialType.System_Object
                || SymbolEqualityComparer.Default.Equals(equals.Parameters[0].Type, type),
            IMethodSymbol
            {
                MethodKind: MethodKind.UserDefinedOperator,
                Name: "op_Equality" or "op_Inequality"
            } => true,
            _ => false,
        };

    /// <summary>表示の順が書き換えで変わらないかの判定</summary>
    /// <param name="members">利用者が書いた member</param>
    /// <param name="properties">状態の property</param>
    /// <returns>表示に出る状態でない member がどれも最後の状態の property より後に宣言されていれば true</returns>
    private static bool PrintsStateFirst(
        IEnumerable<ISymbol> members,
        ImmutableArray<IPropertySymbol> properties
    )
    {
        var last = properties.Max(property => property.Locations[0].SourceSpan.Start);
        return !members.Any(member =>
            member
                is IPropertySymbol
                {
                    IsStatic: false,
                    IsIndexer: false,
                    DeclaredAccessibility: Accessibility.Public,
                    GetMethod.DeclaredAccessibility: Accessibility.Public
                } property
            && !properties.Contains(property, SymbolEqualityComparer.Default)
            && property.Locations[0].SourceSpan.Start < last
        );
    }
}
