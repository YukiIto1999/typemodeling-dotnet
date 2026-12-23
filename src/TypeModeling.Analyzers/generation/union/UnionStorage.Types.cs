using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Generation.Union;

/// <summary>union の保持の配置に使う型の判定と表記</summary>
internal sealed partial class UnionStorage
{
    /// <summary>型を書く nullable の注釈を保つ完全修飾の書式</summary>
    private static readonly SymbolDisplayFormat TypeFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
        );

    /// <summary>型の pattern に書く型の書式
    /// ValueTuple での表記
    /// 理由: 位置の pattern と読まれる tuple の構文</summary>
    private static readonly SymbolDisplayFormat PatternFormat = TypeFormat.AddMiscellaneousOptions(
        SymbolDisplayMiscellaneousOptions.ExpandValueTuple
    );

    /// <summary>Nullable を外した値型の case を持つ field の型</summary>
    /// <param name="caseType">値型の case 型</param>
    /// <returns>Nullable なら基底の型・そうでなければ case 型</returns>
    private static ITypeSymbol Stored(ITypeSymbol caseType) =>
        caseType
            is INamedTypeSymbol
            {
                OriginalDefinition.SpecialType: SpecialType.System_Nullable_T
            } nullable
            ? nullable.TypeArguments[0]
            : caseType;

    /// <summary>型引数を含む型かの判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>型引数を含むなら true
    /// 型の pattern の具体化の後の型での照合</returns>
    /// <remarks>
    /// 明示の stack による型の木の走査
    /// 理由: 型の入れ子の深さに依らない call stack の量と型の大きさに線形の手間
    /// </remarks>
    private static bool IsOpen(ITypeSymbol type)
    {
        var pending = new Stack<ITypeSymbol>();
        pending.Push(type);
        while (pending.Count > 0)
        {
            switch (pending.Pop())
            {
                case ITypeParameterSymbol:
                    return true;
                case IArrayTypeSymbol array:
                    pending.Push(array.ElementType);
                    break;
                case INamedTypeSymbol named:
                    foreach (var argument in named.TypeArguments)
                        pending.Push(argument);

                    if (named.ContainingType is { } containing)
                        pending.Push(containing);

                    break;
            }
        }

        return false;
    }

    /// <summary>値型の値を boxing した値を持ちうる参照型の case 型かの判定</summary>
    /// <param name="referenceCase">参照型の case 型</param>
    /// <returns>interface・型引数・dynamic・object・ValueType・Enum なら true</returns>
    private static bool MayHoldBoxedValue(ITypeSymbol referenceCase) =>
        referenceCase.TypeKind is TypeKind.Interface or TypeKind.TypeParameter or TypeKind.Dynamic
        || referenceCase.SpecialType
            is SpecialType.System_Object
                or SpecialType.System_ValueType
                or SpecialType.System_Enum;

    /// <summary>判別子の field の型</summary>
    /// <param name="largest">最大の判別子</param>
    /// <returns>最大の判別子が入る最小の符号なしの整数型か int</returns>
    private static string TagTypeFor(int largest) =>
        largest switch
        {
            <= byte.MaxValue => "byte",
            <= ushort.MaxValue => "ushort",
            _ => "int",
        };

    /// <summary>top-level の nullable の注釈を外した型の表記</summary>
    /// <param name="type">型</param>
    /// <returns>field と型の pattern に書く型</returns>
    private static string Plain(ITypeSymbol type) =>
        type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(TypeFormat);

    /// <summary>値型の case の field の名前</summary>
    /// <param name="slot">field の位置</param>
    /// <returns>field の参照</returns>
    private static string Slot(int slot) => $"this.__value{slot + 1}";

    /// <summary>値型の case の field の判別子</summary>
    /// <param name="slot">field の位置</param>
    /// <returns>判別子</returns>
    private static int SlotTag(int slot) => FirstSlotTag + slot;

    /// <summary>XML 文書の本文に書く型の表記</summary>
    /// <param name="type">型の表記</param>
    /// <returns>山括弧を escape した表記</returns>
    private static string Escaped(string type) => type.Replace("<", "&lt;").Replace(">", "&gt;");
}
