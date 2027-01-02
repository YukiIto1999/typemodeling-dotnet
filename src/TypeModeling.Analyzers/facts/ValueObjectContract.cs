using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Facts;

/// <summary>ValueObject の generator が出力する member の署名とその署名を生成物として認める規則</summary>
/// <remarks>analyzer が見る最終の compilation での generator の出力と手書きや別の generator が足した宣言の source の出どころでの区別の不可
/// 区別の根拠は署名だけ
/// 同じ署名の member の同じ型への二つの宣言は compile error
/// そのための署名に当たる宣言を認めても同じ経路をもう一つ足す宣言の不在</remarks>
public static class ValueObjectContract
{
    /// <summary>sealed partial class と readonly partial struct に付ける ValueObject 属性の metadata 名</summary>
    internal const string AttributeMetadataName = "TypeModeling.Domain.ValueObjectAttribute";

    /// <summary>旧形の record に付ける基底値の型を型引数に取る ValueObject 属性の metadata 名</summary>
    public const string RecordFormAttributeMetadataName =
        "TypeModeling.Domain.ValueObjectAttribute`1";

    /// <summary>順序の生成を求める Comparable 属性の metadata 名</summary>
    public const string ComparableAttributeMetadataName = "TypeModeling.Domain.ComparableAttribute";

    /// <summary>単位の演算の生成を求める Quantity 属性の metadata 名</summary>
    internal const string QuantityAttributeMetadataName = "TypeModeling.Domain.QuantityAttribute";

    /// <summary>構造の等価の生成を求める Equatable 属性の metadata 名</summary>
    public const string EquatableAttributeMetadataName = "TypeModeling.Domain.EquatableAttribute";

    /// <summary>Result 型の metadata 名</summary>
    public const string ResultMetadataName = "TypeModeling.Domain.Result`2";

    /// <summary>基底値一つの形で生成する検証済みの基底値を公開する property の名前</summary>
    internal const string ValueName = "Value";

    /// <summary>検証の入口の method の名前</summary>
    public const string ParseName = "Parse";

    /// <summary>型に付いた旧形の ValueObject 属性の適用とその属性が指す基底型の取得</summary>
    /// <param name="type">属性を探す型</param>
    /// <param name="attribute">旧形の ValueObject 属性の定義</param>
    /// <returns>旧形の ValueObject 属性を持たない型では null の属性の適用と基底型</returns>
    public static (AttributeData Application, ITypeSymbol Underlying)? Marker(
        INamedTypeSymbol type,
        INamedTypeSymbol attribute
    )
    {
        foreach (var data in type.GetAttributes())
        {
            if (
                data.AttributeClass is { TypeArguments.Length: 1 } candidate
                && SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, attribute)
            )
            {
                return (data, candidate.TypeArguments[0]);
            }
        }

        return null;
    }

    /// <summary>型に付いた属性の適用の取得</summary>
    /// <param name="type">属性を探す型</param>
    /// <param name="attribute">非 generic の属性の定義
    /// compilation が解決できなければ null</param>
    /// <returns>属性の適用
    /// 付いていなければ null</returns>
    internal static AttributeData? Application(
        INamedTypeSymbol type,
        INamedTypeSymbol? attribute
    ) =>
        attribute is null
            ? null
            : type.GetAttributes()
                .FirstOrDefault(data =>
                    SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute)
                );

    /// <summary>検証の入口の署名かの判定</summary>
    /// <param name="method">判定対象の method</param>
    /// <param name="type">値オブジェクトの型</param>
    /// <param name="result">Result の定義
    /// compilation が解決できなければ null</param>
    /// <returns>public static で型引数を持たず値渡しの引数を一つ以上取り <c>Result&lt;自身, 失敗&gt;</c> を返す Parse のときの true</returns>
    /// <remarks>引数一つは基底値一つの形・二つ以上は引数の列が field の列になる複数 field の形</remarks>
    internal static bool IsParse(
        IMethodSymbol method,
        INamedTypeSymbol type,
        INamedTypeSymbol? result
    ) =>
        method
            is {
                Name: ParseName,
                MethodKind: MethodKind.Ordinary,
                IsStatic: true,
                Arity: 0,
                DeclaredAccessibility: Accessibility.Public,
                Parameters.IsEmpty: false,
                ReturnType: INamedTypeSymbol returned,
            }
        && method.Parameters.All(static parameter => parameter.RefKind == RefKind.None)
        && result is not null
        && SymbolEqualityComparer.Default.Equals(returned.OriginalDefinition, result)
        && SymbolEqualityComparer.Default.Equals(returned.TypeArguments[0], type);

    /// <summary>検証の入口の取得</summary>
    /// <param name="type">値オブジェクトの型</param>
    /// <param name="result">Result の定義
    /// compilation が解決できなければ null</param>
    /// <returns>検証の入口の署名に当たる method がちょうど一つならその method・0 個か 2 個以上なら null</returns>
    internal static IMethodSymbol? Parse(INamedTypeSymbol type, INamedTypeSymbol? result)
    {
        IMethodSymbol? found = null;
        foreach (var method in type.GetMembers(ParseName).OfType<IMethodSymbol>())
        {
            if (!IsParse(method, type, result))
                continue;

            if (found is not null)
                return null;

            found = method;
        }

        return found;
    }

    /// <summary>[Quantity] の基底値にできる数の型かの判定</summary>
    /// <param name="underlying">値オブジェクトの基底型</param>
    /// <returns>整数・浮動小数点・decimal の組み込みの型なら true</returns>
    /// <remarks>F# の単位を付けられる型に当たる型
    /// 演算子の生成の組み込みの算術の演算子と checked の変換への依存</remarks>
    internal static bool IsQuantityNumber(ITypeSymbol underlying) =>
        underlying.SpecialType
            is SpecialType.System_SByte
                or SpecialType.System_Byte
                or SpecialType.System_Int16
                or SpecialType.System_UInt16
                or SpecialType.System_Int32
                or SpecialType.System_UInt32
                or SpecialType.System_Int64
                or SpecialType.System_UInt64
                or SpecialType.System_Single
                or SpecialType.System_Double
                or SpecialType.System_Decimal;

    /// <summary>generator が出力する private コンストラクタと同じ署名かの判定</summary>
    /// <param name="constructor">判定対象の instance コンストラクタ</param>
    /// <param name="fields">値オブジェクトの基底型か複数 field の形の field の型の列</param>
    /// <returns>field の型を順に値で受け取る private コンストラクタの場合に true</returns>
    internal static bool IsGeneratedConstructor(
        IMethodSymbol constructor,
        IReadOnlyList<ITypeSymbol> fields
    ) =>
        constructor
            is {
                MethodKind: MethodKind.Constructor,
                IsStatic: false,
                DeclaredAccessibility: Accessibility.Private,
            }
        && constructor.Parameters.Length == fields.Count
        && constructor
            .Parameters.Select((parameter, index) => (parameter, index))
            .All(pair =>
                pair.parameter.RefKind == RefKind.None
                && SymbolEqualityComparer.Default.Equals(pair.parameter.Type, fields[pair.index])
            );

    /// <summary>複数 field の形の Parse の引数から作る property の名前</summary>
    /// <param name="parameter">Parse の引数</param>
    /// <returns>引数の名前の先頭を大文字にした名前</returns>
    internal static string FieldName(IParameterSymbol parameter) =>
        parameter.Name.Length == 0
            ? parameter.Name
            : char.ToUpperInvariant(parameter.Name[0]) + parameter.Name.Substring(1);

    /// <summary>generator が値オブジェクトに出力する公開の property の名前</summary>
    /// <param name="parse">検証の入口</param>
    /// <returns>基底値一つの形では Value・複数 field の形では引数ごとの property の名前</returns>
    internal static IEnumerable<string> GeneratedPropertyNames(IMethodSymbol parse) =>
        parse.Parameters.Length == 1 ? [ValueName] : parse.Parameters.Select(FieldName);
}
