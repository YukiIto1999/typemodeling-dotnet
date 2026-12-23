using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.ClosedType;

/// <summary>閉じた階層のどの型も実装しない interface への明示の変換の検出</summary>
/// <remarks>
/// C# 15 の閉じた class の仕様での明示の変換の不許可: 派生が全て sealed か閉じていてその派生も同じく閉じた階層である class から
/// 階層のどの型も実装しない interface への変換(sealed class の CS0030 と同じ)
/// Roslyn 5.12 の未実装を補う Closed 属性の形と closed の形の両方への適用
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ClosedClassInterfaceConversionAnalyzer : DiagnosticAnalyzer
{
    /// <summary>閉じた階層のどの型も実装しない interface への変換の診断</summary>
    /// <remarks>C# 15 の仕様の CS0030 への対応</remarks>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD040",
        title: "閉じた階層のどの型も実装しない interface への変換",
        messageFormat: "閉じた class '{0}' の階層のどの型も interface '{1}' を実装しないので、変換は必ず失敗する。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>変換の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(Analyze, OperationKind.Conversion);
    }

    /// <summary>閉じた class から interface への cast の検査</summary>
    /// <param name="context">operation 解析 context</param>
    /// <remarks>変換に失敗しても例外にならない as と is は対象外
    /// compiler が変換を認めない場合の compiler の error への委任</remarks>
    private static void Analyze(OperationAnalysisContext context)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (
            conversion.IsImplicit
            || conversion.IsTryCast
            || conversion.Type is not INamedTypeSymbol { TypeKind: TypeKind.Interface } target
            || conversion.Operand.Type is not INamedTypeSymbol source
            || !ClosedTypeSet.IsClosedClass(source)
            || !conversion.GetConversion().Exists
        )
            return;

        var interfaces = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        if (
            !TryGatherInterfaces(source.OriginalDefinition, context.Compilation, interfaces)
            || interfaces.Contains(target.OriginalDefinition)
        )
            return;

        context.ReportDiagnostic(
            Diagnostic.Create(
                Rule,
                conversion.Syntax.GetLocation(),
                source.Name,
                target.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            )
        );
    }

    /// <summary>閉じた階層の型が実装する interface の元定義の収集</summary>
    /// <param name="closed">閉じた class の元定義</param>
    /// <param name="compilation">解析中の compilation</param>
    /// <param name="interfaces">集めた interface の元定義</param>
    /// <returns>階層が閉じていて全ての型の interface を集めた場合に true
    /// 派生が欠けるか sealed でも閉じてもいない派生があれば false</returns>
    private static bool TryGatherInterfaces(
        INamedTypeSymbol closed,
        Compilation compilation,
        HashSet<INamedTypeSymbol> interfaces
    )
    {
        interfaces.UnionWith(closed.AllInterfaces.Select(type => type.OriginalDefinition));
        if (!ClosedSubtypes.TryGetDirectSubtypeDefinitions(closed, compilation, out var subtypes))
            return false;

        foreach (var subtype in subtypes)
        {
            if (subtype.IsSealed)
                interfaces.UnionWith(subtype.AllInterfaces.Select(type => type.OriginalDefinition));
            else if (
                !ClosedTypeSet.IsClosedClass(subtype)
                || !TryGatherInterfaces(subtype, compilation, interfaces)
            )
                return false;
        }

        return true;
    }
}
