using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.CaseShape;

/// <summary>閉じた型と union の case 型の、不変と構造の等価を崩す member の検出</summary>
/// <remarks>
/// F# の record と union の case は作った後に変わらず、構造で比べる。C# では閉じた class とその下の型、union の case 型が case に当たり、
/// 書き込める member と参照で比べる member はどちらも書けるので、case の型の宣言で警告する。
/// 閉じた class は自身と、自身を基底に持つ型を、union は source にある case 型の元定義を対象にする
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CaseShapeAnalyzer : DiagnosticAnalyzer
{
    /// <summary>case 型の書き込める member の診断</summary>
    private static readonly DiagnosticDescriptor MutableRule = new(
        id: "TYPMOD030",
        title: "閉じた型と union の case 型の書き込める field、property、indexer",
        messageFormat: "case 型 '{0}' の '{1}' は書き込めるので、作った後に値が変わる。get か init だけの property か、readonly の field にする。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>case の record の参照で比べる member の診断</summary>
    private static readonly DiagnosticDescriptor ReferenceEqualityRule = new(
        id: "TYPMOD031",
        title: "閉じた型と union の case の record が参照で比べる member を持つこと",
        messageFormat: "record '{0}' の '{1}' は参照で比べる型 '{2}' なので、同じ内容の値が等しくならない。値で比べる型にするか、Equals を書く。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [MutableRule, ReferenceEqualityRule];

    /// <summary>型の宣言の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var inspected = new ConcurrentDictionary<INamedTypeSymbol, byte>(SymbolEqualityComparer.Default);
            start.RegisterSymbolAction(symbol => Analyze(symbol, inspected), SymbolKind.NamedType);
        });
    }

    /// <summary>case 型の宣言の検査</summary>
    /// <param name="context">symbol 解析 context</param>
    /// <param name="inspected">検査を済ませた case 型。union の case 型と閉じた class の下の型を重ねて検査しない</param>
    private static void Analyze(SymbolAnalysisContext context, ConcurrentDictionary<INamedTypeSymbol, byte> inspected)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (IsUnderClosedClass(type))
            Inspect(context, type, inspected);

        if (!UnionTypeSet.IsUnion(type))
            return;

        var sourceCases = UnionTypeSet.CaseTypes(type)
            .OfType<INamedTypeSymbol>()
            .Select(caseType => caseType.OriginalDefinition)
            .Where(definition => SymbolEqualityComparer.Default.Equals(definition.ContainingAssembly, context.Compilation.Assembly) && definition.Locations.Any(location => location.IsInSource));
        foreach (var definition in sourceCases)
            Inspect(context, definition, inspected);
    }

    /// <summary>閉じた class か、その下の型かの判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>自身か基底型のいずれかが閉じた class なら true</returns>
    private static bool IsUnderClosedClass(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (ClosedTypeSet.IsClosedClass(current))
                return true;
        }

        return false;
    }

    /// <summary>一つの case 型の member の検査</summary>
    /// <param name="context">symbol 解析 context</param>
    /// <param name="type">case 型の元定義</param>
    /// <param name="inspected">検査を済ませた case 型</param>
    private static void Inspect(SymbolAnalysisContext context, INamedTypeSymbol type, ConcurrentDictionary<INamedTypeSymbol, byte> inspected)
    {
        if (!inspected.TryAdd(type, 0))
            return;

        foreach (var member in type.GetMembers().Where(IsWritable))
            context.ReportDiagnostic(Diagnostic.Create(MutableRule, member.Locations.FirstOrDefault(), type.Name, member.Name));

        if (!type.IsRecord || DeclaresEquality(type))
            return;

        foreach (var field in type.GetMembers().OfType<IFieldSymbol>().Where(field => !field.IsStatic && !field.IsConst && ComparesByReference(field.Type)))
        {
            var member = field.AssociatedSymbol ?? field;
            context.ReportDiagnostic(Diagnostic.Create(
                ReferenceEqualityRule,
                member.Locations.FirstOrDefault(),
                type.Name,
                member.Name,
                field.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        }
    }

    /// <summary>作った後に書き込める instance の member かの判定</summary>
    /// <param name="member">判定対象の member</param>
    /// <returns>readonly でない field か、init でない set を持つ property と indexer なら true</returns>
    /// <remarks>自動実装の property の暗黙の field は property で判定する。readonly でない record struct の位置引数の property も set を持つ</remarks>
    private static bool IsWritable(ISymbol member) =>
        member switch
        {
            IFieldSymbol field => !field.IsStatic && !field.IsConst && !field.IsReadOnly && !field.IsImplicitlyDeclared,
            IPropertySymbol property => !property.IsStatic && property.SetMethod is { IsInitOnly: false },
            _ => false,
        };

    /// <summary>record 自身が等価を書いたかの判定</summary>
    /// <param name="record">判定対象の record</param>
    /// <returns>自身の型を受ける Equals を利用者が宣言したなら true</returns>
    private static bool DeclaresEquality(INamedTypeSymbol record) =>
        record.GetMembers("Equals").OfType<IMethodSymbol>().Any(method =>
            !method.IsImplicitlyDeclared
            && method.Parameters.Length == 1
            && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type.OriginalDefinition, record));

    /// <summary>Equals が参照で比べる型かの判定</summary>
    /// <param name="type">field の型</param>
    /// <returns>配列か、System.Object の Equals を上書きせず IEquatable&lt;自身&gt; も実装しない class なら true</returns>
    /// <remarks>object、string、delegate、record、型引数、interface、struct は値で比べるか、比べ方が分からないので報告しない</remarks>
    private static bool ComparesByReference(ITypeSymbol type) =>
        type switch
        {
            IArrayTypeSymbol => true,
            INamedTypeSymbol { TypeKind: TypeKind.Class, IsRecord: false, SpecialType: SpecialType.None } named => !OverridesEquals(named) && !IsEquatableToItself(named),
            _ => false,
        };

    /// <summary>System.Object より下の型が Equals(object) を上書きするかの判定</summary>
    /// <param name="type">判定対象の class</param>
    /// <returns>自身か System.Object より下の基底型が Equals(object) を上書きするなら true</returns>
    private static bool OverridesEquals(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            if (current.GetMembers("Equals").OfType<IMethodSymbol>().Any(method => method is { IsOverride: true, Parameters.Length: 1 } && method.Parameters[0].Type.SpecialType == SpecialType.System_Object))
                return true;
        }

        return false;
    }

    /// <summary>IEquatable&lt;自身&gt; を実装するかの判定</summary>
    /// <param name="type">判定対象の class</param>
    /// <returns>IEquatable&lt;自身&gt; を実装するなら true</returns>
    private static bool IsEquatableToItself(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(contract =>
            contract is { Name: "IEquatable", IsGenericType: true, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
            && SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], type));
}
