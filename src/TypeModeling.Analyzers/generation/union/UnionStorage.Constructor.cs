using System.Text;
using Microsoft.CodeAnalysis;

namespace TypeModeling.Analyzers.Generation.Union;

/// <summary>値型の case を持つ union のコンストラクタの source</summary>
internal sealed partial class UnionStorage
{
    /// <summary>case の値を持つ union のコンストラクタの追記</summary>
    /// <param name="builder">source の書き込み先</param>
    /// <param name="type">union 型</param>
    /// <param name="declaration">case 型を宣言する partial void Case</param>
    /// <remarks>
    /// struct の全ての field の既定値での初期化と判別子と case の値の一つの field だけの代入
    /// 理由: case 型の数に比例するコンストラクタごとの代入の回避
    /// </remarks>
    private void AppendConstructor(
        StringBuilder builder,
        INamedTypeSymbol type,
        IMethodSymbol declaration
    )
    {
        var parameter = declaration.Parameters[0];
        var caseType = parameter.Type;
        var name = PartialDeclaration.Escape(parameter.Name);
        var own = caseType.IsReferenceType ? -1 : SlotOf(Stored(caseType));
        var tag = caseType switch
        {
            { IsReferenceType: true } =>
                $"{name} is null ? ({_tagType})0 : ({_tagType}){ReferenceTag}",
            INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } =>
                $"{name}.HasValue ? ({_tagType}){SlotTag(own)} : ({_tagType})0",
            { IsValueType: true } => $"{SlotTag(own)}",
            _ => $"{name} is null ? ({_tagType})0 : ({_tagType}){SlotTag(own)}",
        };
        var held = caseType switch
        {
            { IsReferenceType: true } => $"{Reference} = {name};",
            INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } =>
                $"{Slot(own)} = {name}.GetValueOrDefault();",
            ITypeParameterSymbol when _annotations => $"{Slot(own)} = {name}!;",
            _ => $"{Slot(own)} = {name};",
        };

        builder.AppendLine();
        builder.AppendLine("    /// <summary>case の値を持つ union の構築</summary>");
        builder.AppendLine(
            $"    /// <param name=\"{parameter.Name}\">union が持つ case の値</param>"
        );
        builder.AppendLine("    [global::System.Runtime.CompilerServices.CompilerGenerated]");
        builder.AppendLine($"    {UnionDeclarationSource.ConstructorHead(type, declaration)}");
        builder.AppendLine("    {");
        if (type.IsValueType)
            builder.AppendLine("        this = default;");

        if (_annotations)
        {
            foreach (var slot in _parameterSlots)
            {
                if (slot != own)
                    builder.AppendLine($"        {Slot(slot)} = default!;");
            }
        }

        builder.AppendLine($"        {Tag} = {tag};");
        builder.AppendLine($"        {held}");
        builder.AppendLine($"        {UnionDeclarationSource.CaseCall(declaration, _annotations)}");
        builder.AppendLine("    }");
    }
}
