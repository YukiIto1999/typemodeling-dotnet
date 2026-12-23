using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Generation.Union;

/// <summary>値型の case を boxing せずに保持する union の field・Value・HasValue・TryGetValue・コンストラクタの source</summary>
/// <remarks>
/// C# 15 の custom union の非 boxing の access pattern(HasValue と case 型ごとの TryGetValue)
/// 判別子: 0 は値なし(default と null の case の値)・1 は参照型の case・2 以降は値型の case の field
/// 判別子の型: 最大の判別子が入る最小の符号なしの整数型(byte・ushort・int)
/// 値型の case の保持: Nullable を外した型ごとの field
/// boxing: object の Value の読み出しと値型の case の値の参照型としての取り出しだけ
/// 出力の量: case 型の数と型の入れ子の大きさに線形
/// 理由: コンストラクタごとの一つの field の代入と field 間の照合の generic な helper への集約
/// </remarks>
internal sealed partial class UnionStorage
{
    /// <summary>判別子の field</summary>
    private const string Tag = "this.__case";

    /// <summary>参照型の case の値の field</summary>
    private const string Reference = "this.__reference";

    /// <summary>参照型の case を持つときの判別子</summary>
    private const int ReferenceTag = 1;

    /// <summary>最初の値型の case の field の判別子</summary>
    private const int FirstSlotTag = 2;

    private readonly bool _annotations;
    private readonly ITypeSymbol[] _referenceCases;
    private readonly ITypeSymbol[] _slots;
    private readonly Dictionary<ITypeSymbol, int> _slotPositions;
    private readonly bool _anyOpenSlot;
    private readonly int[] _parameterSlots;
    private readonly bool _referenceMayHoldValue;
    private readonly ITypeSymbol[] _accessTypes;
    private readonly string _tagType;

    /// <summary>case 型からの保持の配置</summary>
    /// <param name="caseTypes">宣言順の case 型</param>
    /// <param name="annotations">nullable の注釈を書けるか</param>
    internal UnionStorage(ITypeSymbol[] caseTypes, bool annotations)
    {
        _annotations = annotations;
        _referenceCases =
        [
            .. caseTypes
                .Where(caseType => caseType.IsReferenceType)
                .Distinct(SymbolEqualityComparer.Default)
                .Cast<ITypeSymbol>(),
        ];
        _slots =
        [
            .. caseTypes
                .Where(UnionDeclarationShape.IsValueTypeCase)
                .Select(Stored)
                .Distinct(SymbolEqualityComparer.Default)
                .Cast<ITypeSymbol>(),
        ];
        _slotPositions = new Dictionary<ITypeSymbol, int>(SymbolEqualityComparer.Default);
        for (var slot = 0; slot < _slots.Length; slot++)
            _slotPositions.Add(_slots[slot], slot);

        _anyOpenSlot = _slots.Any(IsOpen);
        _parameterSlots =
        [
            .. Enumerable
                .Range(0, _slots.Length)
                .Where(slot => _slots[slot].TypeKind == TypeKind.TypeParameter),
        ];
        _referenceMayHoldValue = _referenceCases.Any(MayHoldBoxedValue);
        _accessTypes =
        [
            .. caseTypes
                .Select(caseType => caseType.IsReferenceType ? caseType : Stored(caseType))
                .Distinct(SymbolEqualityComparer.Default)
                .Cast<ITypeSymbol>(),
        ];
        _tagType = TagTypeFor(SlotTag(_slots.Length - 1));
    }

    /// <summary>field・Value・HasValue・コンストラクタ・TryGetValue の追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="type">union 型</param>
    /// <param name="declarations">case 型を宣言する partial void Case</param>
    /// <param name="valueType">Value の型</param>
    internal void Append(
        StringBuilder builder,
        INamedTypeSymbol type,
        ImmutableArray<IMethodSymbol> declarations,
        string valueType
    )
    {
        AppendFields(builder);
        AppendValue(builder, valueType);
        AppendHasValue(builder);
        foreach (var declaration in declarations)
            AppendConstructor(builder, type, declaration);

        var searchesHeld = false;
        foreach (var access in _accessTypes)
            searchesHeld |= AppendTryGetValue(builder, access);

        if (searchesHeld)
            AppendHeldSearch(builder);
    }

    /// <summary>値型の case の field の位置</summary>
    /// <param name="stored">Nullable を外した値型の case 型</param>
    /// <returns>field の位置</returns>
    private int SlotOf(ITypeSymbol stored) => _slotPositions[stored];

    private string Default => _annotations ? "default!" : "default";

    private string ObjectType => _annotations ? "object?" : "object";

    private void AppendFields(StringBuilder builder)
    {
        builder.AppendLine("    /// <summary>保持する case の判別子</summary>");
        builder.AppendLine("    /// <remarks>");
        builder.AppendLine("    /// 0: 値なし");
        if (_referenceCases.Length > 0)
            builder.AppendLine($"    /// {ReferenceTag}: 参照型の case");

        builder.AppendLine($"    /// {FirstSlotTag} 以降: 値型の case の field");
        builder.AppendLine("    /// </remarks>");
        builder.AppendLine($"    private readonly {_tagType} __case;");
        if (_referenceCases.Length > 0)
        {
            builder.AppendLine();
            builder.AppendLine("    /// <summary>参照型の case の値</summary>");
            builder.AppendLine($"    private readonly {ObjectType} __reference;");
        }

        for (var slot = 0; slot < _slots.Length; slot++)
        {
            builder.AppendLine();
            builder.AppendLine(
                $"    /// <summary>判別子 {SlotTag(slot)} の値型の case の値</summary>"
            );
            builder.AppendLine($"    private readonly {Plain(_slots[slot])} __value{slot + 1};");
        }
    }

    private void AppendValue(StringBuilder builder, string valueType)
    {
        var nonNull = _annotations && valueType == "object" ? "!" : "";
        builder.AppendLine();
        builder.AppendLine("    /// <summary>union が持つ case の値</summary>");
        builder.AppendLine("    /// <remarks>値型の case の読み出しごとの boxing</remarks>");
        builder.AppendLine($"    public {valueType} Value");
        builder.AppendLine("    {");
        builder.AppendLine("        get");
        builder.AppendLine("        {");
        builder.AppendLine($"            switch ({Tag})");
        builder.AppendLine("            {");
        if (_referenceCases.Length > 0)
        {
            builder.AppendLine($"                case {ReferenceTag}:");
            builder.AppendLine($"                    return {Reference}{nonNull};");
        }

        for (var slot = 0; slot < _slots.Length; slot++)
        {
            builder.AppendLine($"                case {SlotTag(slot)}:");
            builder.AppendLine($"                    return {Slot(slot)};");
        }

        builder.AppendLine("                default:");
        builder.AppendLine($"                    return null{nonNull};");
        builder.AppendLine("            }");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
    }

    private static void AppendHasValue(StringBuilder builder)
    {
        builder.AppendLine();
        builder.AppendLine("    /// <summary>union が null でない case の値を持つか</summary>");
        builder.AppendLine($"    public bool HasValue => {Tag} != 0;");
    }
}
