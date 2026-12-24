using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Diagnostics.Migration;

/// <summary>C# 15 の union 変換に書き換えられる interface 型の case の値からの new による union の構築の報告</summary>
/// <remarks>
/// C# 15 より前の interface 型の case の値の構築子による union 化
/// 理由: C# が許さない interface からの利用者定義の変換
/// interface 型の値も union にする C# 15 の union 変換
/// 文脈が union 型を決める位置の <c>new Pet(animal)</c> の <c>animal</c> への書き換え
/// 引数の型が構築子の引数の型と同じときだけの報告
/// 目的: 別の case 型を選ぶ変換への意味の変化の回避
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionInterfaceConversionAnalyzer : DiagnosticAnalyzer
{
    /// <summary>union 変換に書き換えられる構築の診断</summary>
    private static readonly DiagnosticDescriptor Rule = new(
        id: "TYPMOD307",
        title: "C# 15 の union 変換に書き換えられる interface の case からの new による構築",
        messageFormat: "interface 型の case の値からの '{0}' の構築は C# 15 の union 変換で書ける。new を外し、値をそのまま '{0}' に変換する。",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true
    );

    /// <summary>対応する診断規則</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    /// <summary>構築の解析の登録</summary>
    /// <param name="context">解析登録 context</param>
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(Analyze, OperationKind.ObjectCreation);
    }

    /// <summary>文脈が union 型を決める位置の interface 型の case の値からの構築の報告</summary>
    /// <param name="context">operation 解析 context</param>
    private static void Analyze(OperationAnalysisContext context)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (
            creation
                is not {
                    Constructor.Parameters.Length: 1,
                    Arguments.Length: 1,
                    Initializer: null,
                    Type: INamedTypeSymbol union
                }
            || creation.Constructor.Parameters[0]
                is not { RefKind: RefKind.None, Type.TypeKind: TypeKind.Interface } parameter
            || creation.Arguments[0].Value is not { } value
            || !CSharp15.HasUnions(creation.Syntax.SyntaxTree)
            || !UnionTypeSet.IsUnion(union)
            || !SymbolEqualityComparer.Default.Equals(value.Type, parameter.Type)
            || !TargetsUnion(creation, union, context.ContainingSymbol)
            || value.Syntax is not ExpressionSyntax expression
            || creation.SemanticModel!.ClassifyConversion(expression, union)
                is not { Exists: true, IsImplicit: true }
        )
            return;

        context.ReportDiagnostic(
            Diagnostic.Create(Rule, creation.Syntax.GetLocation(), union.Name)
        );
    }

    /// <summary>構築を値に置き換えても文脈が値を同じ union 型に変換するかの判定</summary>
    /// <param name="creation">union の構築</param>
    /// <param name="union">union 型</param>
    /// <param name="containingSymbol">構築を含む member</param>
    /// <returns>型を書いた変数か field か property の初期化・union 型の代入先・union 型を返す return か式本体なら true</returns>
    private static bool TargetsUnion(
        IObjectCreationOperation creation,
        INamedTypeSymbol union,
        ISymbol containingSymbol
    ) =>
        creation.Parent switch
        {
            IVariableInitializerOperation { Parent: IVariableDeclaratorOperation declarator } =>
                declarator.Parent?.Syntax is VariableDeclarationSyntax { Type.IsVar: false }
                    && IsUnion(declarator.Symbol.Type, union),
            IFieldInitializerOperation { InitializedFields.Length: 1 } fields => IsUnion(
                fields.InitializedFields[0].Type,
                union
            ),
            IPropertyInitializerOperation { InitializedProperties.Length: 1 } properties => IsUnion(
                properties.InitializedProperties[0].Type,
                union
            ),
            ISimpleAssignmentOperation assignment => assignment.Value == creation
                && IsUnion(assignment.Target.Type, union),
            IReturnOperation { Kind: OperationKind.Return } @return => IsUnion(
                ReturnType(@return, containingSymbol),
                union
            ),
            _ => false,
        };

    /// <summary>return が返す先の関数の戻り値の型</summary>
    /// <param name="return">return の operation
    /// 式本体の暗黙の return も含む対象</param>
    /// <param name="containingSymbol">構築を含む member</param>
    /// <returns>局所関数か member の戻り値の型
    /// 推論や Task が型を決める lambda と async の関数なら null</returns>
    private static ITypeSymbol? ReturnType(IReturnOperation @return, ISymbol containingSymbol)
    {
        for (var ancestor = @return.Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            switch (ancestor)
            {
                case IAnonymousFunctionOperation:
                    return null;
                case ILocalFunctionOperation { Symbol: var local }:
                    return local.IsAsync ? null : local.ReturnType;
            }
        }

        return containingSymbol switch
        {
            IMethodSymbol { IsAsync: false } method => method.ReturnType,
            IPropertySymbol property => property.Type,
            _ => null,
        };
    }

    /// <summary>型が union 型そのものかの判定</summary>
    /// <param name="type">変換先の型</param>
    /// <param name="union">union 型</param>
    /// <returns>同じ型なら true</returns>
    private static bool IsUnion(ITypeSymbol? type, INamedTypeSymbol union) =>
        SymbolEqualityComparer.Default.Equals(type, union);
}
