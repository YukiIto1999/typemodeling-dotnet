using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.MustUse;

/// <summary>使わずに捨てた MustUse の値の検出</summary>
/// <remarks>
/// Rust の must_use と同じく型か method に MustUse を付けた値を式文で捨てるときの警告と属性の理由の文の提示
/// override した基底の method と実装した interface の method からの method の属性の継承
/// 型の属性を当てない型: 捨てても失敗を見落とさない失敗の型が値を持たない Result&lt;Unit, E&gt;
/// 型の属性を当てない呼び出し: 確かめた対象をそのまま返すアサーション
/// await した呼び出しの await の後の型による判定
/// 捨てる値が無い値の無い呼び出しの報告の省略
/// 明示的な破棄として許す discard への代入
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MustUseAnalyzer : DiagnosticAnalyzer
{
    /// <summary>MustUse 属性の metadata 名</summary>
    private const string MustUseAttributeMetadataName = "MustUseAttribute";

    /// <summary>捨てた MustUse の値の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD017",
        title: "使わずに捨てた値",
        messageFormat: "'{0}' の値は使う必要がある。{1}捨てる場合は discard に代入して明示する。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>式文の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(Analyze, OperationKind.ExpressionStatement);
    }

    /// <summary>式文が捨てる値の MustUse の判定</summary>
    /// <param name="context">operation 解析 context</param>
    private static void Analyze(OperationAnalysisContext context)
    {
        var statement = ((IExpressionStatementOperation)context.Operation).Operation;
        var discarded = WhenNotNull(statement);
        if (discarded.Type is not { SpecialType: not SpecialType.System_Void } type)
            return;

        var produced = discarded is IAwaitOperation awaited
            ? WhenNotNull(awaited.Operation)
            : discarded;
        var (name, attribute) = produced switch
        {
            IInvocationOperation invocation => (
                invocation.TargetMethod.Name,
                MethodAttribute(invocation.TargetMethod) ?? ProducedAttribute(invocation, type)
            ),
            IObjectCreationOperation { Type: { } created } => (created.Name, TypeAttribute(type)),
            _ => (string.Empty, null),
        };
        if (attribute is null)
            return;

        context.ReportDiagnostic(
            Diagnostic.Create(Rule, statement.Syntax.GetLocation(), name, ReasonText(attribute))
        );
    }

    /// <summary>条件付きのアクセスが null でないときに評価する式</summary>
    /// <param name="operation">式</param>
    /// <returns>x?.M() なら M() の呼び出し
    /// それ以外は式そのもの</returns>
    private static IOperation WhenNotNull(IOperation operation)
    {
        while (operation is IConditionalAccessOperation conditional)
            operation = conditional.WhenNotNull;

        return operation;
    }

    /// <summary>method か override した基底の method かそれらが実装した interface の method の MustUse 属性</summary>
    /// <param name="method">呼び出した method</param>
    /// <returns>最初に見つけた属性
    /// 無ければ null</returns>
    private static AttributeData? MethodAttribute(IMethodSymbol method)
    {
        for (
            var current = method.ReducedFrom ?? method;
            current is not null;
            current = current.OverriddenMethod
        )
        {
            if ((Attribute(current) ?? ContractAttribute(current)) is { } attribute)
                return attribute;
        }

        return null;
    }

    /// <summary>method が実装した interface の method の MustUse 属性</summary>
    /// <param name="method">class か struct の method</param>
    /// <returns>実装した interface の method の属性
    /// 無ければ null</returns>
    private static AttributeData? ContractAttribute(IMethodSymbol method)
    {
        if (method.ContainingType is not { } type)
            return null;

        var implementation = method.ConstructedFrom;
        return type
            .AllInterfaces.SelectMany(contract =>
                contract.GetMembers(method.Name).OfType<IMethodSymbol>()
            )
            .Where(member =>
                SymbolEqualityComparer.Default.Equals(
                    type.FindImplementationForInterfaceMember(member),
                    implementation
                )
            )
            .Select(Attribute)
            .FirstOrDefault(attribute => attribute is not null);
    }

    /// <summary>呼び出しが作った値の型の MustUse 属性</summary>
    /// <param name="invocation">値を返した呼び出し</param>
    /// <param name="type">捨てた値の型</param>
    /// <returns>型の属性
    /// 型に無いか確かめた対象を返すアサーションなら null</returns>
    private static AttributeData? ProducedAttribute(
        IInvocationOperation invocation,
        ITypeSymbol type
    ) =>
        TypeAttribute(type) is { } attribute && !AssertionLibrary.IsAssertion(invocation)
            ? attribute
            : null;

    /// <summary>捨てた値の型の MustUse 属性</summary>
    /// <param name="type">捨てた値の型</param>
    /// <returns>型の属性
    /// 型に無いか失敗の型が値を持たない Result&lt;Unit, E&gt; なら null</returns>
    private static AttributeData? TypeAttribute(ITypeSymbol type) =>
        IsInfallibleUnitResult(type) ? null : Attribute(type.OriginalDefinition);

    /// <summary>失敗の型が値を持たない Result&lt;Unit, E&gt; かの判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>成功の型が Unit で失敗の型が値を持たない Result なら true</returns>
    private static bool IsInfallibleUnitResult(ITypeSymbol type) =>
        DomainType.Is(type, "Result`2")
        && type is INamedTypeSymbol { TypeArguments: var arguments }
        && DomainType.Is(arguments[0], "Unit")
        && Uninhabited.Is(arguments[1]);

    /// <summary>symbol に付けた MustUse 属性</summary>
    /// <param name="symbol">型か method</param>
    /// <returns>属性
    /// 無ければ null</returns>
    private static AttributeData? Attribute(ISymbol symbol) =>
        symbol
            .GetAttributes()
            .FirstOrDefault(attribute =>
                DomainType.Is(attribute.AttributeClass, MustUseAttributeMetadataName)
            );

    /// <summary>診断の文に含める理由の文</summary>
    /// <param name="attribute">MustUse 属性</param>
    /// <returns>「理由: …」の形の文字列か理由が無ければ空の文字列</returns>
    private static string ReasonText(AttributeData attribute) =>
        attribute.ConstructorArguments is { Length: 1 } arguments
        && arguments[0].Value is string reason
        && reason.TrimEnd('。', '.') is { Length: > 0 } trimmed
            ? $"理由: {trimmed}。"
            : "";
}
