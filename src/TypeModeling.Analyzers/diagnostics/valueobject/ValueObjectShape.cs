using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;
using TypeModeling.Analyzers.Generation;

namespace TypeModeling.Analyzers.Diagnostics.ValueObject;

/// <summary>検証を経ない構築と値の書込の経路を持たない値オブジェクト宣言の形の検査</summary>
/// <remarks>検査は別の generator の出力を含む最終の compilation の symbol に対して行い、generator が出力する private コンストラクタは署名で、Value と field の property は同名の member が一つだけであることで認める。検査範囲は宣言の外から見える経路であり宣言の内側の member が呼べる生成コンストラクタの利用は対象外</remarks>
internal static partial class ValueObjectShape
{
    /// <summary>宣言の形が禁じる経路の列挙</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <param name="fields">値オブジェクトの基底型か field の型の列。Parse が定まらなければ null</param>
    /// <param name="generated">generator が出力する公開の property の名前</param>
    /// <param name="recordForm">旧形の ValueObject&lt;T&gt; を付けた record の形なら true</param>
    /// <returns>禁じる経路ごとの理由の連結であり適合する宣言では空文字列</returns>
    internal static string Violations(
        INamedTypeSymbol type,
        IReadOnlyList<ITypeSymbol>? fields,
        IEnumerable<string> generated,
        bool recordForm
    ) =>
        string.Concat(
            (recordForm ? RecordKindViolations(type) : KindViolations(type))
                .Concat(ContainerViolations(type))
                .Concat(InheritanceViolations(type))
                .Concat(PrimaryConstructorViolations(type))
                .Concat(ConstructorViolations(type, fields))
                .Concat(GeneratedPropertyViolations(type, generated))
                .Concat(WritableStateViolations(type))
        );

    /// <summary>sealed partial class か readonly partial struct でない宣言の理由</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <returns>宣言の種類に関する理由</returns>
    private static IEnumerable<string> KindViolations(INamedTypeSymbol type)
    {
        if (type.IsRecord)
            yield return type.IsValueType ? "record struct である。" : "record である。";

        if (!IsPartial(type))
            yield return "partial ではない。";

        if (type.IsValueType ? !type.IsReadOnly : !type.IsSealed)
            yield return type.IsValueType ? "readonly ではない。" : "sealed ではない。";
    }

    /// <summary>旧形の、partial の sealed な record でない宣言の理由</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <returns>宣言の種類に関する理由</returns>
    private static IEnumerable<string> RecordKindViolations(INamedTypeSymbol type)
    {
        if (!type.IsRecord)
            yield return "record ではない。";

        if (!IsPartial(type))
            yield return "partial ではない。";

        if (!type.IsSealed)
            yield return "sealed ではない。";
    }

    /// <summary>partial でない外側の型を持つ宣言の理由</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <returns>生成の member を足せない外側の型に関する理由</returns>
    private static IEnumerable<string> ContainerViolations(INamedTypeSymbol type)
    {
        if (!PartialDeclaration.AllContainersArePartial(type))
            yield return "外側の型が partial ではない。";
    }

    /// <summary>基底型を持つ宣言の理由</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <returns>基底型に関する理由</returns>
    /// <remarks>struct が常に持つ System.ValueType は宣言した基底型ではない</remarks>
    private static IEnumerable<string> InheritanceViolations(INamedTypeSymbol type)
    {
        if (type.BaseType is { SpecialType: not (SpecialType.System_Object or SpecialType.System_ValueType) } baseType)
        {
            yield return "基底型 "
                + baseType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
                + " を持つ。";
        }
    }

    /// <summary>いずれかの宣言に引数並びがある型の理由</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <returns>primary コンストラクタに関する理由</returns>
    private static IEnumerable<string> PrimaryConstructorViolations(INamedTypeSymbol type)
    {
        if (
            type
                .DeclaringSyntaxReferences.Select(reference => reference.GetSyntax())
                .OfType<TypeDeclarationSyntax>()
                .Any(declaration => declaration.ParameterList is not null)
        )
        {
            yield return "primary コンストラクタを宣言している。";
        }
    }

    /// <summary>generator が出力する一つを除く、copy を含む宣言したコンストラクタの理由</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <param name="fields">値オブジェクトの基底型か field の型の列。Parse が定まらなければ null</param>
    /// <returns>署名が同じ宣言を一つにまとめた、宣言したコンストラクタごとの理由</returns>
    private static IEnumerable<string> ConstructorViolations(
        INamedTypeSymbol type,
        IReadOnlyList<ITypeSymbol>? fields
    )
    {
        var declared = type.InstanceConstructors.Where(IsDeclaredConstructor).ToArray();
        var generated = declared.Count(constructor => IsGenerated(constructor, fields));

        return declared
            .Where(constructor => generated != 1 || !IsGenerated(constructor, fields))
            .Select(constructor =>
                "コンストラクタ " + ConstructorSignature(constructor) + " を宣言している。"
            )
            .Distinct();
    }

    /// <summary>generator が出力するコンストラクタの署名かの判定</summary>
    /// <param name="constructor">宣言したコンストラクタ</param>
    /// <param name="fields">値オブジェクトの基底型か field の型の列。Parse が定まらなければ null</param>
    /// <returns>field の型が定まり、その型の列を値で受け取る private コンストラクタなら true</returns>
    private static bool IsGenerated(IMethodSymbol constructor, IReadOnlyList<ITypeSymbol>? fields) =>
        fields is not null && ValueObjectContract.IsGeneratedConstructor(constructor, fields);

    /// <summary>generator が出力する property と同じ名前の member を別に持つ宣言の理由</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <param name="generated">generator が出力する公開の property の名前</param>
    /// <returns>生成する property と同じ名前の宣言ごとの理由</returns>
    private static IEnumerable<string> GeneratedPropertyViolations(INamedTypeSymbol type, IEnumerable<string> generated) =>
        generated
            .Distinct()
            .Where(name => type.GetMembers(name).Length > 1)
            .Select(name => "生成する member の " + name + " を宣言している。");

    /// <summary>全ての宣言が partial の判定</summary>
    /// <param name="type">値オブジェクト型</param>
    /// <returns>generator の出力を含む全ての宣言が partial の場合に true</returns>
    private static bool IsPartial(INamedTypeSymbol type) =>
        type.DeclaringSyntaxReferences.All(reference =>
            reference.GetSyntax() is TypeDeclarationSyntax declaration
            && declaration.Modifiers.Any(SyntaxKind.PartialKeyword)
        );

    /// <summary>source に書かれたコンストラクタの判定</summary>
    /// <param name="constructor">instance コンストラクタ</param>
    /// <returns>コンストラクタ宣言を持つ場合に true</returns>
    private static bool IsDeclaredConstructor(IMethodSymbol constructor) =>
        constructor.DeclaringSyntaxReferences.Any(reference =>
            reference.GetSyntax() is ConstructorDeclarationSyntax
        );

    /// <summary>コンストラクタの型名と引数型の表記</summary>
    /// <param name="constructor">表記するコンストラクタ</param>
    /// <returns>型名に引数型を括弧で続けた表記</returns>
    private static string ConstructorSignature(IMethodSymbol constructor) =>
        constructor.ContainingType.Name + "(" + ParameterTypes(constructor.Parameters) + ")";

    /// <summary>引数型の表記の連結</summary>
    /// <param name="parameters">表記する引数</param>
    /// <returns>引数型をコンマで区切った表記</returns>
    private static string ParameterTypes(IEnumerable<IParameterSymbol> parameters) =>
        string.Join(
            ", ",
            parameters.Select(parameter =>
                parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            )
        );
}
