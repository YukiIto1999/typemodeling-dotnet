using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;
using static TypeModeling.Analyzers.Facts.Derivation;
using static TypeModeling.Analyzers.Facts.ValueObjectContract;

namespace TypeModeling.Analyzers.Diagnostics.Derivation;

/// <summary>生成後の compilation での構造の順序と等価を導けない member の検査</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DerivationAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor WithoutOrder = new(
        id: "TYPMOD055",
        title: "[Comparable] の型の、順序を持たない member と宣言の順を持たない case",
        messageFormat: "'{0}' の順序を導けない。{1}",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    private static readonly DiagnosticDescriptor ByReference = new(
        id: "TYPMOD057",
        title: "[Equatable] の型が参照で比べる member を持つこと",
        messageFormat: "'{0}' の '{1}' は参照で比べる型 '{2}' なので、同じ内容の値が等しくならない。値で比べる型にするか、Equals を書く。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [WithoutOrder, ByReference];

    /// <summary>型の宣言の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSymbolAction(Analyze, SymbolKind.NamedType);
    }

    /// <summary>TYPMOD031 と同じ等価を手書きした型の参照の警告からの除外</summary>
    private static void Analyze(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        var order = Has(type, ComparableAttributeMetadataName);
        if (!order && !Has(type, EquatableAttributeMetadataName))
            return;

        if (IsValueObject(type))
        {
            if (order)
                CheckValueObject(context, type);
            return;
        }
        if (order)
            CheckOrder(context, type);
        if (!GeneratesEquality(type) || DeclaresEquality(type))
            return;

        foreach (
            var field in Fields(type)
                .Where(field =>
                    ReferenceEquality.ComparesByReference(field.Type, context.Compilation)
                )
        )
        {
            var member = field.AssociatedSymbol ?? field;
            context.ReportDiagnostic(
                Diagnostic.Create(
                    ByReference,
                    member.Locations.FirstOrDefault(),
                    type.Name,
                    member.Name,
                    field.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
                )
            );
        }
    }

    private static bool DeclaresEquality(INamedTypeSymbol type) =>
        type.GetMembers("Equals")
            .OfType<IMethodSymbol>()
            .Any(method =>
                method.Parameters.Length == 1
                && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, type)
                && !method
                    .GetAttributes()
                    .Any(data =>
                        Comparability.FullName(data.AttributeClass)
                        == "System.CodeDom.Compiler.GeneratedCodeAttribute"
                    )
            );

    /// <summary>Parse が受け取る型の引数の順の比較</summary>
    private static void CheckValueObject(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        var parse = Parse(type, context.Compilation.GetTypeByMetadataName(ResultMetadataName));
        if (parse is null)
            return;
        foreach (
            var parameter in parse.Parameters.Where(parameter =>
                !Comparability.Comparable(parameter.Type)
            )
        )
        {
            Report(
                context,
                parameter,
                parse.Parameters.Length == 1
                    ? $"基底値の型 '{parameter.Type}' が順序を持たない。"
                    : $"field '{FieldName(parameter)}' の型 '{parameter.Type}' が順序を持たない。"
            );
        }
    }

    /// <summary>根の状態と順序の宣言を持つべき型の検査</summary>
    private static void CheckOrder(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        if (UnionTypeSet.IsUnion(type))
        {
            foreach (
                var item in UnionTypeSet
                    .CaseTypes(type)
                    .Where(item => !Comparability.Comparable(item))
            )
                Report(context, type, $"union の case 型 '{item}' が順序を持たない。");
            return;
        }
        if (ClosedTypeSet.IsClosedClass(type))
            CheckCases(context, type);
        else if (type.IsAbstract)
            Report(context, type, "abstract の型は閉じた型にする。");

        for (var parent = type.BaseType; parent is not null; parent = parent.BaseType)
        {
            if (Fields(parent).Any())
            {
                Report(context, type, $"基底型 '{parent}' が instance の field を持つ。");
                break;
            }
        }
        CheckFields(context, type, type);
    }

    /// <summary>生成で基底を補った case も含む直接の派生の宣言場所と比較方法の検査</summary>
    /// <remarks>sealed でない具象の case の拒否
    /// 理由: その派生が足した member を比べずに等しいと並べる比較</remarks>
    private static void CheckCases(SymbolAnalysisContext context, INamedTypeSymbol root)
    {
        ClosedSubtypes.TryGetDirectSubtypeDefinitions(root, context.Compilation, out var cases);
        foreach (var nested in cases)
        {
            if (
                !SymbolEqualityComparer.Default.Equals(nested.ContainingType, root)
                || nested.Locations[0].SourceTree != root.Locations[0].SourceTree
            )
                Report(context, nested, $"case '{nested.Name}' は同じファイルで入れ子に宣言する。");
            else if (nested.IsAbstract)
            {
                if (
                    !nested.AllInterfaces.Any(contract =>
                        Comparability.FullName(contract) == "System.IComparable`1"
                        && SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], nested)
                    )
                )
                    Report(
                        context,
                        nested,
                        $"abstract の case '{nested.Name}' は IComparable<自身> を実装する。"
                    );
            }
            else
            {
                if (!nested.IsSealed)
                    Report(context, nested, $"case '{nested.Name}' は sealed にする。");
                CheckFields(context, root, nested);
            }
        }
    }

    /// <summary>根自身の private な状態は読める一方で case の状態に要る根からの可視性</summary>
    private static void CheckFields(
        SymbolAnalysisContext context,
        INamedTypeSymbol root,
        INamedTypeSymbol type
    )
    {
        foreach (var field in Fields(type))
        {
            var member = field.AssociatedSymbol ?? field;
            if (!Readable(field, root, context.Compilation))
                Report(
                    context,
                    member,
                    $"case の member '{member.Name}' を '{root.Name}' から読み取れない。"
                );
            else if (!Comparability.Comparable(field.Type))
                Report(
                    context,
                    member,
                    $"member '{member.Name}' の型 '{field.Type}' が順序を持たない。"
                );
        }
    }

    private static void Report(SymbolAnalysisContext context, ISymbol site, string reason) =>
        context.ReportDiagnostic(
            Diagnostic.Create(
                WithoutOrder,
                site.Locations.FirstOrDefault(),
                context.Symbol.Name,
                reason
            )
        );
}
