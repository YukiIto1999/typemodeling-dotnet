using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Ordering;

/// <summary>比較できない型引数を持つ Result と Option の順序の比較の検出</summary>
/// <remarks>
/// Result と Option は型引数に依らず IComparable と比較の演算子を持ち、比較できない型引数の値を比べると実行時に ArgumentException を投げる。
/// F# の comparison の制約と Rust の Ord の境界に当たる検査として、比較の演算子、CompareTo、比較を求める型引数、並べ替えの鍵と比較子の無い整列の集まりへの使用を報告する。
/// 比較できないことが Result か Option の型引数に由来する型だけを報告し、それ以外の型の比較は .NET の制約と利用者に任せる
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IncomparableOrderingAnalyzer : DiagnosticAnalyzer
{
    /// <summary>比較できない Result と Option の順序の比較の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD050",
        title: "比較できない型引数を持つ Result と Option の順序の比較",
        messageFormat: "'{0}' は比較できない型引数を持ち、順序を比べると実行時に ArgumentException を投げる。型引数に比較できる型を使うか、比べ方を IComparer で渡す。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>鍵の型引数で並べる LINQ の method の名前</summary>
    private static readonly ImmutableHashSet<string> KeyedOrderings = ImmutableHashSet.Create(
        "OrderBy",
        "OrderByDescending",
        "ThenBy",
        "ThenByDescending",
        "MinBy",
        "MaxBy");

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>operation 解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(
            Analyze,
            OperationKind.Binary,
            OperationKind.Invocation,
            OperationKind.ObjectCreation,
            OperationKind.PropertyReference);
    }

    /// <summary>順序を比べる式の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void Analyze(OperationAnalysisContext context)
    {
        if (DefinesOrdering(context.ContainingSymbol))
            return;

        var compared = context.Operation switch
        {
            IBinaryOperation binary => ComparedByOperator(binary),
            IInvocationOperation invocation => ComparedByCall(invocation),
            IObjectCreationOperation creation => ComparedByCreation(creation),
            IPropertyReferenceOperation property => ComparedByDefaultComparer(property.Property),
            _ => null,
        };
        if (compared is not null)
            context.ReportDiagnostic(Diagnostic.Create(Rule, context.Operation.Syntax.GetLocation(), compared.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
    }

    /// <summary>Result と Option 自身の宣言の中かの判定</summary>
    /// <param name="symbol">式を含む member</param>
    /// <returns>Result か Option の宣言の member なら true。順序の定義は全ての型引数について書く</returns>
    private static bool DefinesOrdering(ISymbol symbol)
    {
        for (var type = symbol as INamedTypeSymbol ?? symbol.ContainingType; type is not null; type = type.ContainingType)
        {
            if (IsResultOrOption(type))
                return true;
        }

        return false;
    }

    /// <summary>比較の演算子が比べる比較できない型</summary>
    /// <param name="binary">二項演算</param>
    /// <returns>Result か Option の &lt;、&lt;=、&gt;、&gt;= で、比較できない型引数を持つならその型。それ以外は null</returns>
    private static ITypeSymbol? ComparedByOperator(IBinaryOperation binary) =>
        binary.OperatorKind is BinaryOperatorKind.LessThan or BinaryOperatorKind.LessThanOrEqual or BinaryOperatorKind.GreaterThan or BinaryOperatorKind.GreaterThanOrEqual
        && binary.OperatorMethod?.ContainingType is { } owner
        && Incomparable(owner)
            ? owner
            : null;

    /// <summary>呼び出しが比べる比較できない型</summary>
    /// <param name="invocation">呼び出し</param>
    /// <returns>CompareTo、比較を求める型引数、比較子の無い並べ替えの鍵のうち、比較できない型。無ければ null</returns>
    private static ITypeSymbol? ComparedByCall(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        if (method is { Name: "CompareTo", ContainingType: { } owner } && Incomparable(owner))
            return owner;

        var constrained = method.TypeParameters
            .Where(RequiresComparison)
            .Select(parameter => method.TypeArguments[parameter.Ordinal])
            .FirstOrDefault(Incomparable);
        if (constrained is not null)
            return constrained;

        return method.Parameters.Any(parameter => TakesComparison(parameter.Type)) || SortKey(invocation) is not { } key || !Incomparable(key)
            ? null
            : key;
    }

    /// <summary>比較子を受けない並べ替えと探索の method が比べる鍵の型</summary>
    /// <param name="invocation">呼び出し</param>
    /// <returns>LINQ と Span の並べ替えと最小と最大、List と Array と Span の整列と二分探索が比べる型。それ以外の method は null</returns>
    private static ITypeSymbol? SortKey(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        return FullName(method.ContainingType) switch
        {
            "System.Linq.Enumerable" or "System.Linq.Queryable" when KeyedOrderings.Contains(method.Name) && method.TypeArguments.Length == 2 => method.TypeArguments[1],
            "System.Linq.Enumerable" or "System.Linq.Queryable" when method.Name is "Order" or "OrderDescending" && method.TypeArguments.Length == 1 => method.TypeArguments[0],
            "System.Linq.Enumerable" or "System.Linq.Queryable" or "System.MemoryExtensions" when method.Name is "Min" or "Max" => method.ReturnType,
            "System.Collections.Generic.List`1" when method.Name is "Sort" or "BinarySearch" => method.ContainingType.TypeArguments[0],
            "System.Array" or "System.MemoryExtensions" when method.Name is "Sort" or "BinarySearch" => method.IsGenericMethod ? method.TypeArguments[0] : ElementType(invocation),
            _ => null,
        };
    }

    /// <summary>非 generic の Array.Sort と Array.BinarySearch が並べる配列の要素の型</summary>
    /// <param name="invocation">呼び出し</param>
    /// <returns>最初の引数の変換前の配列の要素の型。配列でなければ null</returns>
    private static ITypeSymbol? ElementType(IInvocationOperation invocation)
    {
        var argument = invocation.Arguments.FirstOrDefault()?.Value;
        if (argument is IConversionOperation conversion)
            argument = conversion.Operand;
        return (argument?.Type as IArrayTypeSymbol)?.ElementType;
    }

    /// <summary>構築する型が比べる比較できない型</summary>
    /// <param name="creation">構築</param>
    /// <returns>比較を求める型引数か、比較子の無い整列の集まりの鍵の型のうち、比較できない型。無ければ null</returns>
    private static ITypeSymbol? ComparedByCreation(IObjectCreationOperation creation)
    {
        if (creation.Type is not INamedTypeSymbol created)
            return null;

        var constrained = created.TypeParameters
            .Where(RequiresComparison)
            .Select(parameter => created.TypeArguments[parameter.Ordinal])
            .FirstOrDefault(Incomparable);
        if (constrained is not null)
            return constrained;

        var key = FullName(created) switch
        {
            "System.Collections.Generic.SortedSet`1" or "System.Collections.Generic.SortedList`2" or "System.Collections.Generic.SortedDictionary`2" => created.TypeArguments[0],
            "System.Collections.Generic.PriorityQueue`2" => created.TypeArguments[1],
            _ => null,
        };
        return key is null || creation.Constructor is null || creation.Constructor.Parameters.Any(parameter => TakesComparison(parameter.Type)) || !Incomparable(key)
            ? null
            : key;
    }

    /// <summary>Comparer&lt;T&gt;.Default が比べる比較できない型</summary>
    /// <param name="property">参照する property</param>
    /// <returns>Comparer&lt;T&gt;.Default の T が比較できなければその型。それ以外は null</returns>
    private static ITypeSymbol? ComparedByDefaultComparer(IPropertySymbol property) =>
        property is { Name: "Default", ContainingType: { } comparer }
        && FullName(comparer) == "System.Collections.Generic.Comparer`1"
        && Incomparable(comparer.TypeArguments[0])
            ? comparer.TypeArguments[0]
            : null;

    /// <summary>型引数が比較を求めるかの判定</summary>
    /// <param name="parameter">型引数</param>
    /// <returns>IComparable か IComparable&lt;T&gt; の制約を持つなら true</returns>
    private static bool RequiresComparison(ITypeParameterSymbol parameter) =>
        parameter.ConstraintTypes.Any(IsComparableInterface);

    /// <summary>引数の型が比べ方を渡すものかの判定</summary>
    /// <param name="type">引数の型</param>
    /// <returns>IComparer、IComparer&lt;T&gt;、Comparison&lt;T&gt; か、それを制約に持つ型引数なら true</returns>
    private static bool TakesComparison(ITypeSymbol type) =>
        type is ITypeParameterSymbol parameter
            ? parameter.ConstraintTypes.Any(TakesComparison)
            : FullName(type) is "System.Collections.IComparer" or "System.Collections.Generic.IComparer`1" or "System.Comparison`1";

    /// <summary>比較できないことが Result か Option の型引数に由来する型かの判定</summary>
    /// <param name="type">比べる型</param>
    /// <returns>比較できない型引数を持つ Result か Option か、それを要素に持つ Nullable と tuple なら true</returns>
    private static bool Incomparable(ITypeSymbol type) =>
        type is INamedTypeSymbol named
        && (IsResultOrOption(named) ? !Arguments(named).All(Comparable) : IsComposite(named) && Arguments(named).Any(Incomparable));

    /// <summary>実行時に Comparer&lt;T&gt;.Default が比べられる型かの判定</summary>
    /// <param name="type">比べる型</param>
    /// <returns>値を持たない型、enum、IComparable か IComparable&lt;自身&gt; を実装する型、比較を制約に持つ型引数、比較できる要素の Result、Option、Nullable、tuple なら true</returns>
    private static bool Comparable(ITypeSymbol type) =>
        type switch
        {
            { TypeKind: TypeKind.Enum or TypeKind.Error or TypeKind.Dynamic } => true,
            ITypeParameterSymbol parameter => parameter.ConstraintTypes.Any(Comparable),
            INamedTypeSymbol named when IsResultOrOption(named) || IsComposite(named) => Arguments(named).All(Comparable),
            _ when Uninhabited.Is(type) => true,
            _ => IsComparableInterface(type) || type.AllInterfaces.Any(contract => IsComparableInterface(contract) && ComparesItself(contract, type)),
        };

    /// <summary>IComparable か IComparable&lt;T&gt; かの判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>System.IComparable か System.IComparable&lt;T&gt; なら true</returns>
    private static bool IsComparableInterface(ITypeSymbol type) =>
        FullName(type) is "System.IComparable" or "System.IComparable`1";

    /// <summary>実装した比較の interface が型自身を比べるかの判定</summary>
    /// <param name="contract">IComparable か IComparable&lt;T&gt;</param>
    /// <param name="type">実装する型</param>
    /// <returns>非 generic の IComparable か、IComparable&lt;型自身&gt; なら true</returns>
    private static bool ComparesItself(INamedTypeSymbol contract, ITypeSymbol type) =>
        !contract.IsGenericType || SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], type);

    /// <summary>Result か Option かの判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>TypeModeling.Domain の Result か Option なら true</returns>
    private static bool IsResultOrOption(INamedTypeSymbol type) =>
        DomainType.Is(type, "Result`2") || DomainType.Is(type, "Option`1");

    /// <summary>要素の比較で比べる型かの判定</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>Nullable、ValueTuple、System.Tuple なら true</returns>
    private static bool IsComposite(INamedTypeSymbol type) =>
        type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
        || type.IsTupleType
        || (type.Name == "Tuple" && type.IsGenericType && type.ContainingNamespace is { Name: "System", ContainingNamespace.IsGlobalNamespace: true });

    /// <summary>名前空間を含む metadata 名</summary>
    /// <param name="type">判定対象の型</param>
    /// <returns>入れ子でない名前付きの型なら「名前空間.metadata 名」、それ以外は null</returns>
    private static string? FullName(ITypeSymbol? type) =>
        type is INamedTypeSymbol { ContainingType: null, ContainingNamespace: { } container } named
            ? container.ToDisplayString() + "." + named.MetadataName
            : null;

    /// <summary>要素の型</summary>
    /// <param name="type">Result、Option、Nullable か tuple</param>
    /// <returns>型引数。名前付きの tuple は基の ValueTuple の型引数</returns>
    private static ImmutableArray<ITypeSymbol> Arguments(INamedTypeSymbol type) =>
        (type.TupleUnderlyingType ?? type).TypeArguments;
}
