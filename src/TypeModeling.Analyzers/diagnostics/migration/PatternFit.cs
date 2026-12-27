using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>pattern が当たる一つの種類の値の範囲</summary>
/// <remarks>and の範囲は小さい方</remarks>
internal enum PatternFit
{
    /// <summary>どの値にも当たらない範囲</summary>
    Never,

    /// <summary>いくつ合わせても全ての値を覆わない範囲
    /// 定数の値</summary>
    Point,

    /// <summary>一つでは全ての値を覆わない範囲</summary>
    Part,

    /// <summary>合わせて全ての値を覆いうる範囲</summary>
    Joint,

    /// <summary>全ての値に当たる範囲</summary>
    Always,
}

/// <summary>pattern が当たる値の範囲の判定</summary>
/// <remarks>
/// C# の compiler の到達の判定に対する安全側の近似
/// 覆ったか分からない範囲の Joint
/// </remarks>
internal static class PatternFits
{
    /// <summary>pattern が当たる値の範囲</summary>
    /// <param name="pattern">pattern の operation</param>
    /// <param name="value">照合する値の種類</param>
    /// <param name="compilation">型の変換を調べる compilation</param>
    /// <returns>種類の値のうち pattern が当たる範囲</returns>
    internal static PatternFit Of(
        IPatternOperation pattern,
        ValueKind value,
        Compilation compilation
    ) =>
        pattern switch
        {
            IDiscardPatternOperation => PatternFit.Always,
            IDeclarationPatternOperation { MatchesNull: true } => PatternFit.Always,
            IDeclarationPatternOperation { MatchedType: { } type } => OfType(
                type,
                value,
                compilation
            ),
            ITypePatternOperation type => OfType(type.MatchedType, value, compilation),
            IConstantPatternOperation constant => OfConstant(constant.Value, value, compilation),
            IRelationalPatternOperation relational => Both(
                PatternFit.Part,
                OfType(relational.Value.Type, value, compilation)
            ),
            INegatedPatternOperation negated => Of(negated.Pattern, value, compilation) switch
            {
                PatternFit.Never => PatternFit.Always,
                PatternFit.Always => PatternFit.Never,
                PatternFit.Point => PatternFit.Part,
                var rest => rest,
            },
            IBinaryPatternOperation { OperatorKind: BinaryOperatorKind.Or } either => Either(
                Of(either.LeftPattern, value, compilation),
                Of(either.RightPattern, value, compilation)
            ),
            IBinaryPatternOperation both => Both(
                Of(both.LeftPattern, value, compilation),
                Of(both.RightPattern, value, compilation)
            ),
            IRecursivePatternOperation recursive => OfRecursive(recursive, value, compilation),
            _ => value.IsNull ? PatternFit.Never : PatternFit.Part,
        };

    /// <summary>定数が当たる値の範囲</summary>
    /// <param name="constant">定数の operation</param>
    /// <param name="value">照合する値の種類</param>
    /// <param name="compilation">型の変換を調べる compilation</param>
    /// <returns>null の定数なら null の値の全て
    /// 二つで全てを覆う bool なら Part で他の定数なら Point</returns>
    internal static PatternFit OfConstant(
        IOperation constant,
        ValueKind value,
        Compilation compilation
    )
    {
        if (constant.ConstantValue is { HasValue: true, Value: null })
            return value.IsNull ? PatternFit.Always : PatternFit.Never;

        return Both(
            constant.Type?.SpecialType == SpecialType.System_Boolean
                ? PatternFit.Part
                : PatternFit.Point,
            OfType(constant.Type, value, compilation)
        );
    }

    /// <summary>どちらかの範囲に入る値の範囲</summary>
    /// <param name="left">左の範囲</param>
    /// <param name="right">右の範囲</param>
    /// <returns>片方が Never か両方が Point なら大きい方
    /// どちらかが Always なら Always で他は Joint</returns>
    internal static PatternFit Either(PatternFit left, PatternFit right)
    {
        var (narrow, wide) = left < right ? (left, right) : (right, left);
        return narrow == PatternFit.Never || wide is PatternFit.Point or PatternFit.Always
            ? wide
            : PatternFit.Joint;
    }

    /// <summary>両方の範囲に入る値の範囲</summary>
    /// <param name="left">左の範囲</param>
    /// <param name="right">右の範囲</param>
    /// <returns>小さい方</returns>
    private static PatternFit Both(PatternFit left, PatternFit right) =>
        left < right ? left : right;

    /// <summary>型を確かめる pattern が当たる値の範囲</summary>
    /// <param name="type">確かめる型</param>
    /// <param name="value">照合する値の種類</param>
    /// <param name="compilation">型の変換を調べる compilation</param>
    /// <returns>値の型が確かめる型へ暗黙に変換できるなら Always で変換が無ければ Never
    /// closed の class の派生の型なら一つで全てを覆いうるので Joint で他の絞る型なら Part</returns>
    private static PatternFit OfType(ITypeSymbol? type, ValueKind value, Compilation compilation)
    {
        if (value.IsNull)
            return PatternFit.Never;

        if (type is null || value.Type is not { } source)
            return PatternFit.Joint;

        var conversion = compilation.ClassifyConversion(source, type);
        if (!conversion.Exists || conversion.IsUserDefined || conversion.IsNumeric)
            return PatternFit.Never;

        if (conversion.IsIdentity || conversion.IsImplicit)
            return PatternFit.Always;

        return ClosedTypeSet.IsClosedClass(source) ? PatternFit.Joint : PatternFit.Part;
    }

    /// <summary>位置と property の pattern が当たる値の範囲</summary>
    /// <param name="recursive">位置か property の pattern の operation</param>
    /// <param name="value">照合する値の種類</param>
    /// <param name="compilation">型の変換を調べる compilation</param>
    /// <returns>型と全ての部分 pattern に当たる範囲</returns>
    /// <remarks>union の値への <c>{ Value: P }</c> の case の値への P としての判定</remarks>
    private static PatternFit OfRecursive(
        IRecursivePatternOperation recursive,
        ValueKind value,
        Compilation compilation
    )
    {
        if (!value.Elements.IsEmpty)
            return recursive.DeconstructionSubpatterns.Length != value.Elements.Length
                ? PatternFit.Joint
                : recursive
                    .DeconstructionSubpatterns.Zip(value.Elements, (element, kind) =>
                        Of(element, kind, compilation)
                    )
                    .Aggregate(Both);

        if (recursive.MatchedType is INamedTypeSymbol union && UnionTypeSet.IsUnion(union))
            return recursive
                .PropertySubpatterns.Select(property =>
                    property.Member
                        is IPropertyReferenceOperation
                        {
                            Property.Name: UnionTypeSet.ValuePropertyName
                        }
                        ? Of(property.Pattern, value, compilation)
                        : PatternFit.Joint
                )
                .Aggregate(PatternFit.Always, Both);

        return recursive
            .DeconstructionSubpatterns.Concat(
                recursive.PropertySubpatterns.Select(property => property.Pattern)
            )
            .Select(member => OfMember(member, compilation))
            .Aggregate(OfType(recursive.MatchedType, value, compilation), Both);
    }

    /// <summary>member に当てた pattern が全ての種類の member の値で当たる範囲</summary>
    /// <param name="pattern">member に当てた pattern</param>
    /// <param name="compilation">型の変換を調べる compilation</param>
    /// <returns>全ての種類で Point 以下なら最も広い範囲で全ての種類で Joint 以上なら最も狭い範囲
    /// 他は Part</returns>
    private static PatternFit OfMember(IPatternOperation pattern, Compilation compilation)
    {
        ImmutableArray<PatternFit> fits =
        [
            .. ValueKind.All(pattern.InputType).Select(kind => Of(pattern, kind, compilation)),
        ];
        var (narrowest, widest) = (fits.Min(), fits.Max());
        if (widest <= PatternFit.Point)
            return widest;

        return narrowest >= PatternFit.Joint ? narrowest : PatternFit.Part;
    }
}
