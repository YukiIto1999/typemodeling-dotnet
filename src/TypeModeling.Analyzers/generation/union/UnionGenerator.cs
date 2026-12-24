using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Generation.Union;

/// <summary>C# 15 の union 宣言と同じ形を C# 14 以前の partial struct に生成する generator</summary>
[Generator]
public sealed class UnionGenerator : IIncrementalGenerator
{
    /// <summary>polyfill と union 宣言の生成の登録</summary>
    /// <param name="context">incremental generator の初期化 context</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static output =>
        {
            output.AddSource(EmbeddedAttributeSource.HintName, EmbeddedAttributeSource.Text);
            output.AddSource(UnionPolyfillSource.HintName, UnionPolyfillSource.Text);
        });

        var nullableAnnotations = context.ParseOptionsProvider.Select(
            static (options, _) =>
                options is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp8 }
        );
        context.RegisterSourceOutput(nullableAnnotations, static (production, annotations) =>
            production.AddSource(
                UnionPolyfillSource.InterfaceHintName,
                UnionPolyfillSource.InterfaceText(annotations)
            )
        );

        var unions = context.SyntaxProvider.ForAttributeWithMetadataName(
            UnionTypeSet.UnionAttributeMetadataName,
            predicate: static (node, _) => node is TypeDeclarationSyntax,
            transform: static (attributeContext, _) =>
                attributeContext.TargetSymbol is INamedTypeSymbol type
                    ? UnionDeclarationSource.Build(
                        type,
                        (TypeDeclarationSyntax)attributeContext.TargetNode
                    )
                    : null
        );

        context.RegisterSourceOutput(
            unions.Where(static union => union is not null),
            static (production, union) => production.AddSource(union!.HintName, union.Text)
        );
    }
}
