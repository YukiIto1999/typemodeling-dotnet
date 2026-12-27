using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;
using TypeModeling.Analyzers.Generation;
using TypeModeling.Analyzers.Generation.Derivation;
using TypeModeling.Analyzers.Generation.NestedCase;
using static TypeModeling.Analyzers.Diagnostics.Migration.EquatableRecordMembers;
using DerivationFacts = TypeModeling.Analyzers.Facts.Derivation;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>record に書き換えられる class の宣言</summary>
/// <param name="Type">[Equatable] の class か閉じた class</param>
/// <param name="Declaration">利用者が書いた唯一の宣言</param>
/// <param name="Properties">位置引数にする宣言の順の get だけの自動実装の property</param>
/// <param name="Constructor">引数を property に順に代入するだけのコンストラクタ
/// 位置引数にする property が無いときの null</param>
/// <param name="KeepPartial">他の宣言か partial の member が残るために partial を残すなら true</param>
public sealed record EquatableRecordTarget(
    INamedTypeSymbol Type,
    ClassDeclarationSyntax Declaration,
    ImmutableArray<IPropertySymbol> Properties,
    ConstructorDeclarationSyntax? Constructor,
    bool KeepPartial
);

/// <summary>[Equatable] の class とそれを case に持つ閉じた class の等価・表示・複製を保つ record への書き換えの判定</summary>
/// <remarks>
/// instance の field の全てを EqualityComparer で比べる generator の等価と同じ record の等価
/// 位置引数の property を先に並べる表示
/// 位置引数でない公開の property が状態の property より前にあるときの順の変化
/// record が class を基底型にできず class が record を基底型にできないための閉じた class と全ての case の一度の書き換え
/// </remarks>
public static class EquatableRecordShape
{
    /// <summary>一緒に書き換える宣言の取得</summary>
    /// <param name="type">階層の根の型</param>
    /// <param name="compilation">型の compilation</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>根が先頭の閉じた class と全ての case の宣言か [Equatable] の class の一つの宣言
    /// 書き換えで意味か compile の結果が変わる型か基底の class を持つ型なら空</returns>
    public static ImmutableArray<EquatableRecordTarget> Targets(
        INamedTypeSymbol type,
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        var hierarchy = new List<INamedTypeSymbol>();
        if (
            type
                is not {
                    TypeKind: TypeKind.Class,
                    IsStatic: false,
                    IsRecord: false,
                    BaseType.SpecialType: SpecialType.System_Object
                }
            || !Collect(type, compilation, hierarchy)
            || !hierarchy.Any(IsEquatable)
        )
            return [];

        var vanishing = hierarchy.SelectMany(VanishingSources).ToImmutableHashSet();
        var targets = hierarchy
            .Select(member => Target(member, vanishing, compilation, cancellationToken))
            .ToArray();
        return targets.Contains(null) ? [] : [.. targets.OfType<EquatableRecordTarget>()];
    }

    /// <summary>閉じた class の下の全ての型の集め</summary>
    /// <param name="type">型</param>
    /// <param name="compilation">型の compilation</param>
    /// <param name="hierarchy">型と閉じた class の下の型を足す並び</param>
    /// <returns>全ての case が見えるなら true</returns>
    private static bool Collect(
        INamedTypeSymbol type,
        Compilation compilation,
        List<INamedTypeSymbol> hierarchy
    )
    {
        hierarchy.Add(type);
        return !ClosedTypeSet.IsClosedClass(type)
            || (
                ClosedSubtypes.TryGetDirectSubtypeDefinitions(type, compilation, out var cases)
                && cases.All(nested => Collect(nested, compilation, hierarchy))
            );
    }

    /// <summary>[Equatable] の付いた型かの判定</summary>
    /// <param name="type">型</param>
    /// <returns>[Equatable] が付いていれば true</returns>
    private static bool IsEquatable(INamedTypeSymbol type) =>
        DerivationFacts.Has(type, ValueObjectContract.EquatableAttributeMetadataName);

    /// <summary>書き換えの後に生成されなくなる source の名前</summary>
    /// <param name="type">書き換える型</param>
    /// <returns>順序の無い型の等価の source と sealed と基底型を補う source の hint 名</returns>
    private static IEnumerable<string> VanishingSources(INamedTypeSymbol type)
    {
        yield return PartialDeclaration.HintName(type, NestedCaseGenerator.SourceSuffix);
        if (!DerivationFacts.Has(type, ValueObjectContract.ComparableAttributeMetadataName))
            yield return PartialDeclaration.HintName(type, DerivationGenerator.SourceSuffix);
    }

    /// <summary>一つの型の書き換えられる宣言の取得</summary>
    /// <param name="type">[Equatable] の class か閉じた class</param>
    /// <param name="vanishing">書き換えの後に生成されなくなる source の名前</param>
    /// <param name="compilation">型の compilation</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>書き換えられる宣言
    /// 書き換えで意味か compile の結果が変わる型なら null</returns>
    private static EquatableRecordTarget? Target(
        INamedTypeSymbol type,
        ImmutableHashSet<string> vanishing,
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        var closed = ClosedTypeSet.IsClosedClass(type);
        if (
            !IsClassForm(type, closed)
            || Declaration(type, cancellationToken) is not { } declaration
        )
            return null;

        var members = type.GetMembers()
            .Where(member =>
                !member.IsImplicitlyDeclared
                && !GeneratedSyntax.IsGenerated(member, cancellationToken)
            )
            .ToImmutableArray();
        var properties = members
            .OfType<IPropertySymbol>()
            .Where(property => !closed && IsState(property, cancellationToken))
            .ToImmutableArray();
        if (
            !DerivationFacts
                .Fields(type)
                .All(field =>
                    field.AssociatedSymbol is IPropertySymbol property
                    && properties.Contains(property, SymbolEqualityComparer.Default)
                )
            || members.Any(member => Conflicts(member, type))
            || !(closed ? !members.Any(IsPrinted) : PrintsStateFirst(members, properties))
        )
            return null;

        var constructor = EquatableRecordConstructor.Find(
            members,
            properties,
            compilation,
            cancellationToken
        );
        if (constructor is null && !properties.IsEmpty)
            return null;

        return new EquatableRecordTarget(
            type,
            declaration,
            properties,
            constructor,
            RemainingParts.NeedPartial(type, declaration, [], tree =>
                vanishing.Contains(Path.GetFileName(tree.FilePath))
            )
        );
    }

    /// <summary>生成した等価を使う case の class か状態の無い閉じた class かの判定</summary>
    /// <param name="type">型</param>
    /// <param name="closed">閉じた class なら true</param>
    /// <returns>[Equatable] で等価を生成する class か [Equatable] を付けない abstract の閉じた class なら true</returns>
    private static bool IsClassForm(INamedTypeSymbol type, bool closed) =>
        !DerivationFacts.IsValueObject(type)
        && IsEquatable(type) != closed
        && (closed ? type.IsAbstract : DerivationFacts.GeneratesEquality(type));

    /// <summary>利用者が書いた唯一の宣言の取得</summary>
    /// <param name="type">型</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>record を使える版の位置引数の無い class の宣言
    /// 宣言が分かれているか record を使えない版か生成 code の宣言のときの null</returns>
    /// <remarks>他の generator の出力の宣言も数える宣言
    /// 理由: 書き換えた record と残る partial class の種類の違い</remarks>
    private static ClassDeclarationSyntax? Declaration(
        INamedTypeSymbol type,
        CancellationToken cancellationToken
    )
    {
        var declarations = type
            .DeclaringSyntaxReferences.Where(reference =>
                !PartialDeclaration.IsOutput(reference.SyntaxTree)
            )
            .Select(reference => reference.GetSyntax(cancellationToken))
            .ToArray();
        return
            declarations.Length == 1
            && declarations[0] is ClassDeclarationSyntax { ParameterList: null } declaration
            && ((CSharpParseOptions)declaration.SyntaxTree.Options).LanguageVersion
                >= LanguageVersion.CSharp9
            && !GeneratedSyntax.IsGenerated(declaration.SyntaxTree, cancellationToken)
            ? declaration
            : null;
    }
}
