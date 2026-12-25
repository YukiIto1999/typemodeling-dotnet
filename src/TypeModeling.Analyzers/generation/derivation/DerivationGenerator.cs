using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;
using TypeModeling.Analyzers.Generation.Union;
using static TypeModeling.Analyzers.Facts.ValueObjectContract;

namespace TypeModeling.Analyzers.Generation.Derivation;

/// <summary>値オブジェクト以外の partial の宣言に構造の等価と順序を足す generator</summary>
[Generator]
public sealed class DerivationGenerator : IIncrementalGenerator
{
    /// <summary>生成する source の名前の末尾</summary>
    internal const string SourceSuffix = ".Derivation.g.cs";

    /// <summary>二つの属性が別の宣言にあっても両方があるときの Comparable の側での一度だけの生成</summary>
    /// <param name="context">incremental generator の初期化 context</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        Register(context, ComparableAttributeMetadataName);
        Register(context, EquatableAttributeMetadataName);
    }

    /// <summary>生成の属性に対応する宣言の登録</summary>
    private static void Register(
        IncrementalGeneratorInitializationContext context,
        string attribute
    )
    {
        var sources = context.SyntaxProvider.ForAttributeWithMetadataName(
            attribute,
            predicate: static (node, _) => node is TypeDeclarationSyntax,
            transform: (application, _) => Build(application, attribute)
        );
        context.RegisterSourceOutput(
            sources.Where(static source => source is not null),
            static (production, source) => production.AddSource(source!.HintName, source.Text)
        );
    }

    /// <summary>値オブジェクトと具体的な値を持たない abstract の型での等価の生成の省略</summary>
    private static GeneratedSource? Build(GeneratorAttributeSyntaxContext context, string attribute)
    {
        if (
            context.TargetSymbol is not INamedTypeSymbol type
            || type.IsStatic
            || Facts.Derivation.IsValueObject(type)
            || !PartialDeclaration.AllContainersArePartial(type)
        )
            return null;

        var order = attribute == ComparableAttributeMetadataName;
        var equality = Facts.Derivation.GeneratesEquality(type);
        if (!order && (!equality || Facts.Derivation.Has(type, ComparableAttributeMetadataName)))
            return null;

        var annotations = UnionDeclarationShape.LanguageHasNullableAnnotations(
            context.TargetNode.SyntaxTree
        );
        return new DerivationSource(type, context.SemanticModel.Compilation, annotations).Build(
            equality,
            order
        );
    }
}
